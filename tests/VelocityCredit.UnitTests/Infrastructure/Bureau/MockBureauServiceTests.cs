using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using VelocityCredit.Domain.Abstractions;
using VelocityCredit.Domain.Enums;
using VelocityCredit.Infrastructure.Bureau;
using VelocityCredit.Infrastructure.Options;
using Xunit;

namespace VelocityCredit.UnitTests.Infrastructure.Bureau;

[Trait("Category", "Unit")]
[Trait("Feature", "Bureau")]
public class MockBureauServiceTests
{
    private static MockBureauService CreateSut(
        double failureRate = 0.0,
        int cacheValidityDays = 90,
        int mockMaxLatencyMs = 0)
    {
        var opts = new BureauOptions
        {
            Provider = "Mock",
            CacheValidityDays = cacheValidityDays,
            SimulatedFailureRate = failureRate,
            MockMaxLatencyMs = mockMaxLatencyMs,
        };
        var monitor = new TestOptionsMonitor<BureauOptions>(opts);
        return new MockBureauService(monitor, TimeProvider.System, NullLogger<MockBureauService>.Instance);
    }

    private static BureauCheckRequest MakeRequest(string pan = "ABCDE1234F") =>
        new(BorrowerId: Guid.NewGuid(),
            PanNumber: pan,
            FullName: "Ada Lovelace",
            DateOfBirth: new DateOnly(1990, 5, 1),
            MobileNumber: "+919999999999");

    // ── Determinism ───────────────────────────────────────────────────────────

    [Fact]
    public async Task FetchScoreAsync_SamePan_ReturnsSameScoreAcrossInstances()
    {
        var req = MakeRequest("AAAAA1111A");

        var r1 = await CreateSut().FetchScoreAsync(req);
        var r2 = await CreateSut().FetchScoreAsync(req);

        r1.Score.Should().Be(r2.Score);
        r1.Source.Should().Be(BureauScoreSource.Mock);
        r2.Source.Should().Be(BureauScoreSource.Mock);
    }

    [Fact]
    public async Task FetchScoreAsync_PanIsCaseAndWhitespaceInsensitive()
    {
        var raw = await CreateSut().FetchScoreAsync(MakeRequest("  abcde1234f  "));
        var canonical = await CreateSut().FetchScoreAsync(MakeRequest("ABCDE1234F"));

        raw.Score.Should().Be(canonical.Score);
    }

    [Fact]
    public async Task FetchScoreAsync_DifferentPans_GenerallyProduceDifferentScores()
    {
        var sut = CreateSut();
        var a = await sut.FetchScoreAsync(MakeRequest("AAAAA1111A"));
        var b = await sut.FetchScoreAsync(MakeRequest("ZZZZZ9999Z"));
        var c = await sut.FetchScoreAsync(MakeRequest("QWERT5678Y"));

        // Not a strong cryptographic claim — three well-spread PANs
        // should not collide into a single score.
        (new[] { a.Score, b.Score, c.Score }).Distinct().Should().HaveCountGreaterThan(1);
    }

    // ── Distribution & clamping ───────────────────────────────────────────────

    [Fact]
    public async Task FetchScoreAsync_ScoreAlwaysWithinCibilBand()
    {
        var sut = CreateSut();

        for (var i = 0; i < 200; i++)
        {
            var pan = $"ZZZZZ{i:D4}Z";
            var r = await sut.FetchScoreAsync(MakeRequest(pan));
            r.Score.Should().BeInRange(300, 900, $"PAN {pan}");
        }
    }

    [Fact]
    public void ComputeScore_LargePanSweep_StaysInBandAndHasPlausibleMean()
    {
        // Sanity check — mean of deterministic scores over a large PAN
        // sweep should be close to the configured target (720) because
        // the Gaussian is clipped, and every value must stay in [300, 900].
        var scores = Enumerable.Range(0, 5000)
            .Select(i => MockBureauService.ComputeScore($"SWEEP{i:D5}"))
            .ToArray();

        scores.Should().OnlyContain(s => s >= 300 && s <= 900);
        scores.Average().Should().BeInRange(680, 760);
    }

    // ── Response envelope ─────────────────────────────────────────────────────

    [Fact]
    public async Task FetchScoreAsync_PopulatesAllResponseFields()
    {
        var result = await CreateSut(cacheValidityDays: 45).FetchScoreAsync(MakeRequest());

        result.Source.Should().Be(BureauScoreSource.Mock);
        result.ProviderReference.Should().StartWith("MOCK-");
        result.Validity.Should().Be(TimeSpan.FromDays(45));
        result.CheckedAtUtc.Kind.Should().Be(DateTimeKind.Utc);
        result.RawResponseJson.Should().NotBeNullOrEmpty();
    }

    [Fact]
    public async Task FetchScoreAsync_RawPayloadDoesNotContainRawPan()
    {
        const string pan = "FULLPANVIS1";

        var result = await CreateSut().FetchScoreAsync(MakeRequest(pan));

        result.RawResponseJson.Should().NotBeNull();
        result.RawResponseJson!.Should().NotContain(pan);
        result.RawResponseJson!.Should().Contain("FU"); // masked head
        result.RawResponseJson!.Should().Contain("S1"); // masked tail
    }

    // ── Failure injection ─────────────────────────────────────────────────────

    [Fact]
    public async Task FetchScoreAsync_WithFailureRateOne_AlwaysThrowsSimulatedFailure()
    {
        var sut = CreateSut(failureRate: 1.0);

        var act = () => sut.FetchScoreAsync(MakeRequest());

        var ex = await act.Should().ThrowAsync<BureauCheckException>();
        ex.Which.Reason.Should().Be(BureauCheckFailureReason.SimulatedFailure);
    }

    [Fact]
    public async Task FetchScoreAsync_WithFailureRateZero_NeverFails()
    {
        var sut = CreateSut(failureRate: 0.0);
        for (var i = 0; i < 20; i++)
        {
            var r = await sut.FetchScoreAsync(MakeRequest($"NOFAIL{i:D4}X"));
            r.Score.Should().BeInRange(300, 900);
        }
    }

    [Fact]
    public async Task FetchScoreAsync_WithBlankPan_ThrowsContractError()
    {
        var sut = CreateSut();

        var act = () => sut.FetchScoreAsync(MakeRequest("  "));

        var ex = await act.Should().ThrowAsync<BureauCheckException>();
        ex.Which.Reason.Should().Be(BureauCheckFailureReason.ProviderContractError);
    }

    // ── PAN masking ───────────────────────────────────────────────────────────

    [Theory]
    [InlineData("ABCDE1234F", "AB******4F")]
    [InlineData("XY12", "****")]      // length <= 4 — fully masked
    [InlineData("ABC", "***")]
    [InlineData("", "****")]
    public void MaskPan_MasksExpectedCharacters(string input, string expected)
    {
        MockBureauService.MaskPan(input).Should().Be(expected);
    }

    private sealed class TestOptionsMonitor<T> : IOptionsMonitor<T>
    {
        public TestOptionsMonitor(T current) { CurrentValue = current; }
        public T CurrentValue { get; }
        public T Get(string? name) => CurrentValue;
        public IDisposable? OnChange(Action<T, string?> listener) => null;
    }
}
