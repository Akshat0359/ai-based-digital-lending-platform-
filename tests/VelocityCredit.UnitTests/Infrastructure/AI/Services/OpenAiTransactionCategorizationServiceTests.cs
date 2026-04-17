using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using VelocityCredit.Application.Abstractions.AI;
using VelocityCredit.Infrastructure.AI.Services;
using VelocityCredit.Infrastructure.Options;
using Xunit;

namespace VelocityCredit.UnitTests.Infrastructure.AI.Services;

/// <summary>
/// Unit tests for <see cref="OpenAiTransactionCategorizationService"/>.
/// <para>
/// These tests exercise behavior that is observable without a real OpenAI
/// round-trip: configuration gating, empty-input short-circuit, defensive
/// deduplication, and the "return null on failure" contract that drives the
/// keyword-engine fallback.
/// </para>
/// </summary>
[Trait("Category", "Unit")]
[Trait("Feature", "AI")]
[Trait("Component", "TransactionCategorization")]
public class OpenAiTransactionCategorizationServiceTests
{
    private static OpenAiTransactionCategorizationService CreateSut(string? apiKey)
    {
        var options = Options.Create(new AiOptions
        {
            OpenAI = new OpenAIOptions { ApiKey = apiKey },
            TransactionCategorization = new TransactionCategorizationOptions
            {
                ModelId = "gpt-5.4-nano",
                MaxDescriptionsPerBatch = 50,
                TimeoutSeconds = 5,
            },
        });

        return new OpenAiTransactionCategorizationService(
            options,
            NullLogger<OpenAiTransactionCategorizationService>.Instance);
    }

    [Fact]
    public void IsConfigured_NoApiKey_ReturnsFalse()
    {
        var sut = CreateSut(apiKey: null);

        sut.IsConfigured.Should().BeFalse();
    }

    [Fact]
    public void IsConfigured_EmptyApiKey_ReturnsFalse()
    {
        var sut = CreateSut(apiKey: "   ");

        sut.IsConfigured.Should().BeFalse();
    }

    [Fact]
    public void IsConfigured_WithApiKey_ReturnsTrue()
    {
        var sut = CreateSut(apiKey: "sk-test-key");

        sut.IsConfigured.Should().BeTrue();
    }

    [Fact]
    public async Task CategorizeAsync_NotConfigured_ReturnsNullForFallback()
    {
        var sut = CreateSut(apiKey: null);

        var result = await sut.CategorizeAsync(
            [new TransactionDescriptionInput("SWIGGY ORDER", false)]);

        // Returning null is the contract that signals "please fall back to
        // the keyword-based engine".
        result.Should().BeNull();
    }

    [Fact]
    public async Task CategorizeAsync_EmptyInput_ReturnsEmptyListWithoutApiCall()
    {
        // Empty input short-circuits: we must not fail over to the keyword
        // engine — there's simply nothing to categorize.
        var sut = CreateSut(apiKey: null); // even when not configured
        var result = await sut.CategorizeAsync([]);

        result.Should().NotBeNull();
        result.Should().BeEmpty();
    }

    [Fact]
    public async Task CategorizeAsync_OnlyBlankDescriptions_ReturnsEmptyList()
    {
        var sut = CreateSut(apiKey: "sk-test-key");

        var result = await sut.CategorizeAsync(
        [
            new TransactionDescriptionInput("   ", false),
            new TransactionDescriptionInput(string.Empty, true),
        ]);

        // After filtering blanks the defensive-dedup pass yields zero rows,
        // so the service returns an empty result without calling the API.
        result.Should().NotBeNull();
        result.Should().BeEmpty();
    }

    [Fact]
    public async Task CategorizeAsync_NullDescriptionsList_Throws()
    {
        var sut = CreateSut(apiKey: "sk-test-key");

        var act = async () => await sut.CategorizeAsync(null!);

        await act.Should().ThrowAsync<ArgumentNullException>();
    }

    [Fact]
    public void Constructor_NullOptions_Throws()
    {
        Action act = () => _ = new OpenAiTransactionCategorizationService(
            aiOptions: null!,
            logger: NullLogger<OpenAiTransactionCategorizationService>.Instance);

        act.Should().Throw<ArgumentNullException>();
    }
}
