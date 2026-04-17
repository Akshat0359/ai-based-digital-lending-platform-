using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.ChatCompletion;
using Microsoft.SemanticKernel.Connectors.OpenAI;
using VelocityCredit.Application.Abstractions.AI;
using VelocityCredit.Application.Analytics;
using VelocityCredit.Infrastructure.Options;

namespace VelocityCredit.Infrastructure.AI.Services;

/// <summary>
/// OpenAI GPT-based implementation of <see cref="ITransactionCategorizationAiService"/>.
/// <para>
/// Uses Microsoft Semantic Kernel with the OpenAI chat-completion connector
/// and JSON mode to obtain structured categorizations against the expanded
/// 30-category taxonomy defined in <see cref="TransactionCategoryTaxonomy"/>.
/// </para>
/// <para>
/// The service is strictly best-effort: any upstream error (missing API key,
/// network failure, timeout, malformed JSON, missing rows) causes
/// <see cref="CategorizeAsync"/> to return <see langword="null"/> so the caller
/// can fall back to the keyword-based engine.
/// </para>
/// </summary>
public sealed class OpenAiTransactionCategorizationService : ITransactionCategorizationAiService
{
    private readonly TransactionCategorizationOptions _options;
    private readonly OpenAiOptions _openAiOptions;
    private readonly ILogger<OpenAiTransactionCategorizationService> _logger;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        NumberHandling = JsonNumberHandling.AllowReadingFromString,
    };

    // Keep the system prompt cached so we don't rebuild the 30-category list
    // on every call (the taxonomy is static).
    private static readonly string SystemPrompt = BuildSystemPrompt();

    public OpenAiTransactionCategorizationService(
        IOptions<AiOptions> aiOptions,
        ILogger<OpenAiTransactionCategorizationService> logger)
    {
        ArgumentNullException.ThrowIfNull(aiOptions);
        _options = aiOptions.Value.TransactionCategorization;
        _openAiOptions = aiOptions.Value.OpenAI;
        _logger = logger;
    }

    /// <summary>Returns true when an OpenAI API key is available.</summary>
    public bool IsConfigured => !string.IsNullOrWhiteSpace(_openAiOptions.ApiKey);

    /// <inheritdoc />
    public async Task<IReadOnlyList<GptCategorizationResult>?> CategorizeAsync(
        IReadOnlyList<TransactionDescriptionInput> descriptions,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(descriptions);

        if (descriptions.Count == 0)
        {
            return Array.Empty<GptCategorizationResult>();
        }

        if (!IsConfigured)
        {
            _logger.LogInformation(
                "OpenAI API key not configured — skipping GPT categorization (caller will fall back).");
            return null;
        }

        // Defensive deduplication: callers should already dedupe but we guard
        // against redundant tokens here as well.
        var unique = descriptions
            .Where(d => !string.IsNullOrWhiteSpace(d.Description))
            .GroupBy(d => (d.Description.Trim(), d.IsCredit))
            .Select(g => new TransactionDescriptionInput(g.Key.Item1, g.Key.IsCredit))
            .ToList();

        if (unique.Count == 0)
        {
            return Array.Empty<GptCategorizationResult>();
        }

        try
        {
            var results = new List<GptCategorizationResult>(unique.Count);

            // Batch if we exceed MaxDescriptionsPerBatch.
            var batchSize = Math.Max(1, _options.MaxDescriptionsPerBatch);
            for (var offset = 0; offset < unique.Count; offset += batchSize)
            {
                var batch = unique.Skip(offset).Take(batchSize).ToList();
                var batchResult = await CategorizeBatchAsync(batch, cancellationToken)
                    .ConfigureAwait(false);

                if (batchResult is null)
                {
                    return null; // propagate failure to trigger fallback
                }

                results.AddRange(batchResult);
            }

            _logger.LogInformation(
                "GPT categorization succeeded for {Count} unique description(s).",
                results.Count);

            return results;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex) // Safety net — any unexpected error triggers fallback.
        {
            _logger.LogWarning(
                ex,
                "GPT transaction categorization failed; caller should use keyword fallback.");
            return null;
        }
    }

    private async Task<IReadOnlyList<GptCategorizationResult>?> CategorizeBatchAsync(
        IReadOnlyList<TransactionDescriptionInput> batch,
        CancellationToken cancellationToken)
    {
        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(TimeSpan.FromSeconds(Math.Max(1, _options.TimeoutSeconds)));

        try
        {
            var kernel = BuildKernel();
            var chat = kernel.GetRequiredService<IChatCompletionService>();

            var history = new ChatHistory(SystemPrompt);
            history.AddUserMessage(BuildUserMessage(batch));

            var settings = new OpenAIPromptExecutionSettings
            {
                MaxTokens = _options.MaxTokens,
                Temperature = _options.Temperature,
                ResponseFormat = "json_object",
            };

            var response = await chat
                .GetChatMessageContentAsync(history, settings, kernel, timeoutCts.Token)
                .ConfigureAwait(false);

            var content = response.Content;
            if (string.IsNullOrWhiteSpace(content))
            {
                _logger.LogWarning("GPT categorization returned empty content.");
                return null;
            }

            return ParseResponse(content, batch);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            _logger.LogWarning(
                "GPT categorization timed out after {Seconds}s; caller should fall back.",
                _options.TimeoutSeconds);
            return null;
        }
        catch (HttpRequestException ex)
        {
            _logger.LogWarning(ex, "GPT categorization HTTP failure; caller should fall back.");
            return null;
        }
    }

    private Kernel BuildKernel()
    {
        var builder = Kernel.CreateBuilder();
        builder.AddOpenAIChatCompletion(
            modelId: _options.ModelId,
            apiKey: _openAiOptions.ApiKey!);
        return builder.Build();
    }

    private IReadOnlyList<GptCategorizationResult>? ParseResponse(
        string content,
        IReadOnlyList<TransactionDescriptionInput> batch)
    {
        ResponseEnvelope? envelope;
        try
        {
            envelope = JsonSerializer.Deserialize<ResponseEnvelope>(content, JsonOptions);
        }
        catch (JsonException ex)
        {
            _logger.LogWarning(ex, "GPT response was not valid JSON.");
            return null;
        }

        if (envelope?.Categorizations is null || envelope.Categorizations.Count == 0)
        {
            _logger.LogWarning("GPT response did not contain a categorizations array.");
            return null;
        }

        // Build a lookup keyed on (Description, IsCredit) so we can align the
        // model's responses with our original inputs — GPT may reorder rows.
        var byKey = new Dictionary<(string Description, bool IsCredit), ResponseRow>();
        foreach (var row in envelope.Categorizations)
        {
            if (string.IsNullOrWhiteSpace(row.Description) || string.IsNullOrWhiteSpace(row.Category))
            {
                continue;
            }
            byKey[(row.Description.Trim(), row.IsCredit)] = row;
        }

        var results = new List<GptCategorizationResult>(batch.Count);
        foreach (var input in batch)
        {
            if (!byKey.TryGetValue((input.Description.Trim(), input.IsCredit), out var row))
            {
                // Row missing — fall back to the entire batch so the caller can
                // use the deterministic keyword engine (partial results could
                // silently misclassify transactions).
                _logger.LogWarning(
                    "GPT response missing row for description '{Description}' (isCredit={IsCredit}).",
                    input.Description, input.IsCredit);
                return null;
            }

            var category = TransactionCategoryTaxonomy.All.Contains(row.Category, StringComparer.OrdinalIgnoreCase)
                ? row.Category
                : TransactionCategoryTaxonomy.Uncategorized;

            var confidence = row.Confidence switch
            {
                < 0m => 0m,
                > 1m => 1m,
                _ => row.Confidence,
            };

            results.Add(new GptCategorizationResult(
                Description: input.Description,
                IsCredit: input.IsCredit,
                Category: category,
                SubCategory: string.IsNullOrWhiteSpace(row.SubCategory) ? null : row.SubCategory,
                Confidence: confidence,
                IsLikelyRecurring: row.IsLikelyRecurring));
        }

        return results;
    }

    private static string BuildUserMessage(IReadOnlyList<TransactionDescriptionInput> batch)
    {
        var payload = new
        {
            descriptions = batch.Select(d => new
            {
                description = d.Description,
                isCredit = d.IsCredit,
            }),
        };
        return JsonSerializer.Serialize(payload);
    }

    private static string BuildSystemPrompt()
    {
        var income = string.Join("\n", TransactionCategoryTaxonomy.IncomeCategories.Select(c => "  - " + c));
        var expense = string.Join("\n", TransactionCategoryTaxonomy.ExpenseCategories.Select(c => "  - " + c));
        var transfer = string.Join("\n", TransactionCategoryTaxonomy.TransferCategories.Select(c => "  - " + c));

        return $$"""
            You are a financial transaction categorizer for Indian bank statements.
            For each input (description, isCredit) pair, assign EXACTLY ONE category
            from the list below. Use the isCredit flag to disambiguate descriptions
            that could be income OR expense (e.g., INTEREST, INSURANCE, FD, HDFC BANK TRANSFER).

            INCOME CATEGORIES (use only when isCredit = true):
            {{income}}

            EXPENSE CATEGORIES (use only when isCredit = false):
            {{expense}}

            TRANSFER / UNCATEGORIZED (either direction):
            {{transfer}}

            Use Indian banking context: UPI, NEFT, IMPS, RTGS, SIP, LIC, CIBIL, etc.

            For each input also produce:
              - subCategory: an optional short label (e.g., merchant or bank name, or null)
              - confidence: number in [0, 1]
              - isLikelyRecurring: true if the description and category suggest a
                regularly recurring transaction (salary, EMI, rent, SIP, subscription,
                utility, insurance premium). Otherwise false.

            Respond with a single JSON object of the form:
            {
              "categorizations": [
                {
                  "description": "<echo input description>",
                  "isCredit": <echo input isCredit>,
                  "category": "<exact category name from the lists above>",
                  "subCategory": "<string or null>",
                  "confidence": <number 0..1>,
                  "isLikelyRecurring": <true|false>
                }
              ]
            }

            Return EXACTLY one entry per input row, preserving the original
            description text and isCredit flag so the caller can match rows.
            Do not wrap the JSON in code fences or commentary.
            """;
    }

    // ── JSON DTOs for GPT response parsing ────────────────────────────────────

    private sealed class ResponseEnvelope
    {
        [JsonPropertyName("categorizations")]
        public List<ResponseRow>? Categorizations { get; set; }
    }

    private sealed class ResponseRow
    {
        [JsonPropertyName("description")] public string Description { get; set; } = "";
        [JsonPropertyName("isCredit")] public bool IsCredit { get; set; }
        [JsonPropertyName("category")] public string Category { get; set; } = "";
        [JsonPropertyName("subCategory")] public string? SubCategory { get; set; }
        [JsonPropertyName("confidence")] public decimal Confidence { get; set; }
        [JsonPropertyName("isLikelyRecurring")] public bool IsLikelyRecurring { get; set; }
    }
}
