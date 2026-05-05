using MediatR;
using Microsoft.Extensions.Logging;
using System.Diagnostics;
using System.Text.Json;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Abstractions.AI;
using VelocityCredit.Application.Analytics.Commands;
using VelocityCredit.Application.Analytics.Events;
using VelocityCredit.Application.Analytics;
using VelocityCredit.Application.Common;
using VelocityCredit.Contracts.Analytics;
using VelocityCredit.Domain.Entities.Analytics;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Application.Analytics.Handlers;

/// <summary>
/// Orchestrates the end-to-end transaction log processing workflow.
/// The handler performs file persistence metadata creation, CSV parsing,
/// GPT-first categorization with keyword fallback, recurrence detection,
/// financial statement generation, and final persistence.
/// </summary>
/// <remarks>
/// This handler is intentionally NOT wrapped by <c>TransactionBehavior</c>:
/// it stages two <c>SaveChangesAsync</c> calls so the audit row remains
/// durable even when parsing fails, and it publishes
/// <c>TransactionLogParsedEvent</c> as a non-idempotent side effect that
/// must not be re-executed by an EF Core retrying execution strategy.
/// See <c>UploadTransactionLogCommand</c> for the full rationale.
/// </remarks>
public class UploadTransactionLogCommandHandler
    : BaseCommandHandler, IRequestHandler<UploadTransactionLogCommand, Result<TransactionLogSummaryDto>>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly TransactionParserResolver _parserResolver;
    private readonly TransactionCategorizationEngine _categorizationEngine;
    private readonly RecurrenceDetector _recurrenceDetector;
    private readonly ITransactionCategorizationAiService _categorizationAiService;
    private readonly IPublisher _publisher;

    public UploadTransactionLogCommandHandler(
        IUnitOfWork unitOfWork,
        TransactionParserResolver parserResolver,
        TransactionCategorizationEngine categorizationEngine,
        RecurrenceDetector recurrenceDetector,
        ITransactionCategorizationAiService categorizationAiService,
        IPublisher publisher,
        ICurrentUser currentUser,
        ILogger<UploadTransactionLogCommandHandler> logger)
        : base(currentUser, logger)
    {
        _unitOfWork = unitOfWork;
        _parserResolver = parserResolver;
        _categorizationEngine = categorizationEngine;
        _recurrenceDetector = recurrenceDetector;
        _categorizationAiService = categorizationAiService;
        _publisher = publisher;
    }

    /// <summary>
    /// Executes the upload orchestration workflow and returns the persisted
    /// transaction log summary for downstream analytics and AI modules.
    /// </summary>
    public async Task<Result<TransactionLogSummaryDto>> Handle(
        UploadTransactionLogCommand request,
        CancellationToken cancellationToken)
    {
        var userId = GetCurrentUserId("upload transaction log");
        var startedAt = DateTime.UtcNow;
        var stopwatch = Stopwatch.StartNew();

        var format = ResolveFileFormat(request.FileName);
        if (format is null)
            return Result<TransactionLogSummaryDto>.Failure("Unsupported file format. Only CSV uploads are supported.");

        Logger.LogInformation(
            "Upload pipeline starting. User={UserId} File={FileName} SizeBytes={FileSizeBytes} Bank={BankName} Format={Format}",
            userId, request.FileName, request.FileSizeBytes, request.BankName, format);

        // Capture and persist a durable metadata record first so parse outcomes
        // (success, partial, or failure) are always auditable.
        var log = new TransactionLog
        {
            UserId = userId,
            BorrowerId = await TryResolveBorrowerIdAsync(userId, cancellationToken),
            FileName = request.FileName,
            StoredFileName = $"{Guid.NewGuid():N}{Path.GetExtension(request.FileName).ToLowerInvariant()}",
            ContentType = request.ContentType,
            FileSizeBytes = request.FileSizeBytes,
            StoragePath = BuildStoragePath(userId),
            FileFormat = format.Value,
            BankName = request.BankName,
        };

        await _unitOfWork.TransactionLogs.AddAsync(log, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        Logger.LogInformation(
            "Upload audit row persisted. TransactionLogId={TransactionLogId} ElapsedMs={ElapsedMs}",
            log.Id, stopwatch.ElapsedMilliseconds);

        FinancialStatement? generatedStatement = null;
        try
        {
            log.StartParsing();

            // Reset stream position so parser can consume from beginning.
            if (request.FileStream.CanSeek)
                request.FileStream.Seek(0L, SeekOrigin.Begin);

            var parser = _parserResolver.Resolve(request.ContentType, Path.GetExtension(request.FileName));
            var parseStartMs = stopwatch.ElapsedMilliseconds;
            var parseResult = await parser.ParseAsync(request.FileStream, cancellationToken);
            Logger.LogInformation(
                "CSV parse complete. TransactionLogId={TransactionLogId} Rows={RowCount} Errors={ErrorCount} ParseDurationMs={ParseDurationMs}",
                log.Id, parseResult.Rows.Count, parseResult.Errors.Count, stopwatch.ElapsedMilliseconds - parseStartMs);

            log.BankName ??= parseResult.DetectedBankName;
            log.AccountNumberLast4 ??= parseResult.DetectedAccountLast4;

            var categorizeStartMs = stopwatch.ElapsedMilliseconds;
            var transactionRecords = await BuildTransactionRecordsAsync(log.Id, parseResult.Rows, cancellationToken);
            Logger.LogInformation(
                "Categorization complete. TransactionLogId={TransactionLogId} Records={RecordCount} CategorizeDurationMs={CategorizeDurationMs}",
                log.Id, transactionRecords.Count, stopwatch.ElapsedMilliseconds - categorizeStartMs);

            var recurrenceStartMs = stopwatch.ElapsedMilliseconds;
            ApplyRecurrenceSignals(transactionRecords);
            Logger.LogInformation(
                "Recurrence detection complete. TransactionLogId={TransactionLogId} RecurrenceDurationMs={RecurrenceDurationMs}",
                log.Id, stopwatch.ElapsedMilliseconds - recurrenceStartMs);

            if (transactionRecords.Count > 0)
            {
                await _unitOfWork.TransactionRecords.AddRangeAsync(transactionRecords, cancellationToken);

                var statementRecords = transactionRecords
                    .Where(r => !IsTransferCategory(r.GetEffectiveCategory()))
                    .ToList();

                var statementStartMs = stopwatch.ElapsedMilliseconds;
                generatedStatement = FinancialStatementGenerator.Generate(
                    statementRecords,
                    userId,
                    log.BorrowerId,
                    log.Id);
                await _unitOfWork.FinancialStatements.AddAsync(generatedStatement, cancellationToken);
                Logger.LogInformation(
                    "Financial statement generated. TransactionLogId={TransactionLogId} StatementId={StatementId} TotalIncome={TotalIncome} TotalExpenses={TotalExpenses} NetSavings={NetSavings} SavingsRate={SavingsRate} StatementDurationMs={StatementDurationMs}",
                    log.Id,
                    generatedStatement.Id,
                    generatedStatement.TotalIncome,
                    generatedStatement.TotalExpenses,
                    generatedStatement.NetSavings,
                    generatedStatement.SavingsRate,
                    stopwatch.ElapsedMilliseconds - statementStartMs);
            }

            FinalizeParsingStatus(log, parseResult.Errors, transactionRecords.Count, startedAt, stopwatch.ElapsedMilliseconds);
        }
        catch (Exception ex)
        {
            Logger.LogError(ex, "Transaction log parsing failed for log {TransactionLogId}", log.Id);
            log.FailParsing(JsonSerializer.Serialize(new[] { new { message = ex.Message } }), startedAt.AddMilliseconds(stopwatch.ElapsedMilliseconds));
        }

        var saveStartMs = stopwatch.ElapsedMilliseconds;
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        Logger.LogInformation(
            "Persisted parsed transaction log + records + statement. TransactionLogId={TransactionLogId} Status={ParseStatus} SaveDurationMs={SaveDurationMs}",
            log.Id, log.ParseStatus, stopwatch.ElapsedMilliseconds - saveStartMs);

        // Orchestration: notify downstream AI modules that a fresh log +
        // financial statement are available. Subscribers (anomaly detection,
        // financial health) run best-effort and their failures MUST NOT affect
        // the upload outcome. We therefore:
        //   * swallow any exception from inline handlers, and
        //   * publish with CancellationToken.None so a client-abort after the
        //     upload was already persisted does not skip orchestration.
        if (log.ParseStatus is ParseStatus.Parsed or ParseStatus.PartiallyParsed)
        {
            try
            {
                var publishStartMs = stopwatch.ElapsedMilliseconds;
                await _publisher.Publish(
                    new TransactionLogParsedEvent(
                        TransactionLogId: log.Id,
                        UserId: userId,
                        BorrowerId: log.BorrowerId,
                        RecordCount: log.RecordCount,
                        FinancialStatementId: generatedStatement?.Id),
                    CancellationToken.None);
                Logger.LogInformation(
                    "TransactionLogParsedEvent published. TransactionLogId={TransactionLogId} PublishDurationMs={PublishDurationMs}",
                    log.Id, stopwatch.ElapsedMilliseconds - publishStartMs);
            }
            catch (Exception ex)
            {
                // Logged at Error so AI/bureau subscriber faults (feature
                // mismatches, ONNX failures, downstream timeouts) are visible
                // in operator logs even though we deliberately swallow them
                // to keep the user-visible upload result successful.
                Logger.LogError(
                    ex,
                    "Publishing TransactionLogParsedEvent for log {TransactionLogId} failed; upload result is unaffected. ExceptionType={ExceptionType}",
                    log.Id,
                    ex.GetType().FullName);
            }
        }

        Logger.LogInformation(
            "Upload pipeline completed. TransactionLogId={TransactionLogId} Status={ParseStatus} TotalDurationMs={TotalDurationMs}",
            log.Id, log.ParseStatus, stopwatch.ElapsedMilliseconds);

        return Result<TransactionLogSummaryDto>.Success(log.ToSummaryDto());
    }

    /// <summary>
    /// Builds transaction records by using GPT categorization as the primary
    /// classifier and the deterministic keyword engine as a resilient fallback.
    /// </summary>
    private async Task<List<TransactionRecord>> BuildTransactionRecordsAsync(
        Guid transactionLogId,
        IReadOnlyList<RawTransactionRow> rows,
        CancellationToken cancellationToken)
    {
        if (rows.Count == 0)
            return [];

        var uniqueInputs = rows
            .Select(r => new TransactionDescriptionInput(r.Description, r.Type == TransactionType.Credit))
            .DistinctBy(x => (x.Description.Trim(), x.IsCredit))
            .ToList();

        var gptResults = await _categorizationAiService.CategorizeAsync(uniqueInputs, cancellationToken);
        var gptLookup = gptResults?
            .ToDictionary(
                x => (x.Description.Trim(), x.IsCredit),
                x => x,
                EqualityComparer<(string Description, bool IsCredit)>.Default);

        if (gptLookup is null)
        {
            Logger.LogWarning("GPT categorization unavailable; using keyword fallback for transaction log {TransactionLogId}", transactionLogId);
        }

        return rows.Select(row => CreateTransactionRecord(row, transactionLogId, gptLookup)).ToList();
    }

    /// <summary>
    /// Converts a parsed raw row into a persisted transaction entity using
    /// AI result when available, otherwise fallback categorization.
    /// </summary>
    private TransactionRecord CreateTransactionRecord(
        RawTransactionRow row,
        Guid transactionLogId,
        IReadOnlyDictionary<(string Description, bool IsCredit), GptCategorizationResult>? gptLookup)
    {
        var isCredit = row.Type == TransactionType.Credit;
        var key = (row.Description.Trim(), isCredit);

        if (gptLookup is not null && gptLookup.TryGetValue(key, out var gpt))
        {
            return new TransactionRecord
            {
                TransactionLogId = transactionLogId,
                RowNumber = row.RowNumber,
                TransactionDate = row.TransactionDate,
                Description = row.Description,
                Amount = row.Amount,
                TransactionType = row.Type,
                RunningBalance = row.RunningBalance,
                Category = gpt.Category,
                SubCategory = gpt.SubCategory,
                CategoryConfidence = gpt.Confidence,
                IsRecurring = gpt.IsLikelyRecurring || TransactionCategoryTaxonomy.IsInherentlyRecurring(gpt.Category),
            };
        }

        var fallback = _categorizationEngine.Categorise(row.Description, isCredit);
        return new TransactionRecord
        {
            TransactionLogId = transactionLogId,
            RowNumber = row.RowNumber,
            TransactionDate = row.TransactionDate,
            Description = row.Description,
            Amount = row.Amount,
            TransactionType = row.Type,
            RunningBalance = row.RunningBalance,
            Category = fallback.Category,
            SubCategory = fallback.SubCategory,
            CategoryConfidence = fallback.Confidence,
            IsRecurring = fallback.IsLikelyRecurring || TransactionCategoryTaxonomy.IsInherentlyRecurring(fallback.Category),
        };
    }

    /// <summary>
    /// Enriches recurrence marks by combining date-interval detection with
    /// category-based recurrence hints already attached during categorization.
    /// </summary>
    private void ApplyRecurrenceSignals(List<TransactionRecord> transactionRecords)
    {
        var recurrenceCandidates = transactionRecords
            .Select(r => new TransactionForDetection(r.Id, r.Description, r.TransactionDate))
            .ToList();

        var detectedPatterns = _recurrenceDetector
            .Detect(recurrenceCandidates)
            .ToDictionary(x => x.TransactionId, x => x.Pattern);

        foreach (var record in transactionRecords)
        {
            if (detectedPatterns.TryGetValue(record.Id, out var pattern))
            {
                record.IsRecurring = true;
                record.RecurrencePattern = pattern;
            }
            else if (record.IsRecurring)
            {
                // Preserve category/GPT signal even when interval evidence is
                // insufficient for a strict weekly/monthly pattern label.
                record.RecurrencePattern = "LikelyRecurring";
            }
        }
    }

    /// <summary>
    /// Applies parsed/error outcomes onto the transaction log lifecycle state.
    /// </summary>
    private static void FinalizeParsingStatus(
        TransactionLog log,
        IReadOnlyList<ParseError> parseErrors,
        int recordCount,
        DateTime startedAt,
        long elapsedMs)
    {
        var parsedAt = startedAt.AddMilliseconds(elapsedMs);

        if (parseErrors.Count == 0)
        {
            log.CompleteParsing(recordCount, parsedAt, elapsedMs);
            return;
        }

        var serializedErrors = JsonSerializer.Serialize(parseErrors);
        if (recordCount > 0)
            log.CompleteWithErrors(recordCount, serializedErrors, parsedAt, elapsedMs);
        else
            log.FailParsing(serializedErrors, parsedAt);
    }

    /// <summary>
    /// Builds a deterministic storage path placeholder for future external
    /// storage integration while retaining traceability today.
    /// </summary>
    private static string BuildStoragePath(Guid userId) =>
        $"uploads/analytics/{userId:D}/{DateTime.UtcNow:yyyy/MM/dd}";

    private static bool IsTransferCategory(string category) =>
        string.Equals(category, TransactionCategoryTaxonomy.TransferInterAccount, StringComparison.OrdinalIgnoreCase)
        || string.Equals(category, TransactionCategoryTaxonomy.LegacyTransfer, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Resolves file extension into domain file format enum.
    /// </summary>
    private static FileFormat? ResolveFileFormat(string fileName) =>
        Path.GetExtension(fileName).ToLowerInvariant() switch
        {
            ".csv" => FileFormat.Csv,
            _ => null,
        };

    /// <summary>
    /// Resolves borrower id for the current user when a borrower profile exists.
    /// Upload should still proceed for users that have not created borrower data.
    /// </summary>
    private async Task<Guid?> TryResolveBorrowerIdAsync(Guid userId, CancellationToken cancellationToken)
    {
        var borrower = await _unitOfWork.Borrowers.GetByUserIdAsync(userId, cancellationToken);
        return borrower?.Id;
    }
}
