using FluentAssertions;
using VelocityCredit.Domain.ValueObjects;
using VelocityCredit.Infrastructure.AI.Mappers;
using Xunit;

namespace VelocityCredit.UnitTests.Infrastructure.AI.Mappers;

[Trait("Category", "Unit")]
[Trait("Feature", "AI")]
[Trait("Component", "FeatureMapper")]
public class AnomalyDetectionFeatureMapperTests
{
    private readonly AnomalyDetectionFeatureMapper _mapper = new();

    [Fact]
    public void Map_ReturnsCorrectFeatureCount()
    {
        var features = CreateDefaultFeatures();
        var result = _mapper.Map(features);
        result.Should().HaveCount(AnomalyDetectionFeatureMapper.FeatureCount);
    }

    [Fact]
    public void Map_ComputesAmountLog()
    {
        var features = CreateDefaultFeatures(amount: 5000m);
        var result = _mapper.Map(features);
        result[0].Should().BeApproximately(MathF.Log(1 + 5000f), 0.001f);
    }

    [Theory]
    [InlineData(3.0f, 1f)]  // Z-score > 2 → high amount
    [InlineData(2.1f, 1f)]  // Z-score > 2 → high amount
    [InlineData(1.5f, 0f)]  // Z-score ≤ 2 → normal
    [InlineData(0f, 0f)]    // No deviation
    public void Map_HighAmountFlag(float zScore, float expected)
    {
        var features = CreateDefaultFeatures(amountZScore: zScore);
        var result = _mapper.Map(features);
        result[1].Should().Be(expected);
    }

    [Theory]
    [InlineData(1000, 1f)]  // Round amount
    [InlineData(1500, 1f)]  // Also round (1500 % 100 == 0)
    [InlineData(1234, 0f)]  // Not round
    public void Map_RoundAmountFlag(decimal amount, float expected)
    {
        var features = CreateDefaultFeatures(amount: amount);
        var result = _mapper.Map(features);
        result[2].Should().Be(expected);
    }

    [Fact]
    public void Map_NightFlag()
    {
        var nightFeatures = CreateDefaultFeatures(isNight: true);
        var dayFeatures = CreateDefaultFeatures(isNight: false);

        _mapper.Map(nightFeatures)[5].Should().Be(1f);
        _mapper.Map(dayFeatures)[5].Should().Be(0f);
    }

    [Theory]
    [InlineData(0, 0f)] // UPI
    [InlineData(1, 1f)] // NEFT
    [InlineData(4, 4f)] // Card
    public void Map_ChannelEncoding(int channel, float expected)
    {
        AnomalyDetectionFeatureMapper.MapChannel(channel).Should().Be(expected);
    }

    [Theory]
    [InlineData(4, 2f)]  // Card → credit(2)
    [InlineData(0, 3f)]  // UPI → debit(3)
    [InlineData(1, 3f)]  // NEFT → debit(3)
    public void Map_CardTypeDerivation(int channel, float expected)
    {
        AnomalyDetectionFeatureMapper.DeriveCardType(channel).Should().Be(expected);
    }

    [Fact]
    public void Map_IsoScoreIsZero_OptionA()
    {
        var features = CreateDefaultFeatures();
        var result = _mapper.Map(features);
        result[15].Should().Be(0f); // iso_score = 0 (Option A)
    }

    [Fact]
    public void Map_UnavailableFeaturesAreZero()
    {
        var features = CreateDefaultFeatures();
        var result = _mapper.Map(features);
        result[7].Should().Be(0f);  // card_brand_encoded
        result[9].Should().Be(0f);  // email_domain_encoded
        result[10].Should().Be(0f); // device_type_encoded
        result[11].Should().Be(0f); // match_m4_encoded
    }

    [Fact]
    public void Map_DefaultAddrCountIsOne()
    {
        var features = CreateDefaultFeatures();
        var result = _mapper.Map(features);
        result[12].Should().Be(1f); // addr_count default
    }

    private static TransactionFeatures CreateDefaultFeatures(
        decimal amount = 1000m,
        float amountZScore = 0.5f,
        int hour = 14,
        int dayOfWeek = 2,
        bool isNight = false,
        int transactionCount24h = 5,
        int channelEncoded = 0,
        int daysSinceFirstTransaction = 365)
    {
        return new TransactionFeatures(
            amount, amountZScore, hour, dayOfWeek, isNight,
            transactionCount24h, channelEncoded, daysSinceFirstTransaction);
    }
}
