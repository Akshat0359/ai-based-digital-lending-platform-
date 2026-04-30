using System.Text.Json;
using VelocityCredit.Domain.ValueObjects;
using FluentAssertions;
using Xunit;

namespace VelocityCredit.UnitTests.Domain.ValueObjects;

[Trait("Category", "Unit")]
[Trait("Feature", "Razorpay")]
[Trait("ValueObject", "RazorpayEventEnvelope")]
public class RazorpayEventEnvelopeTests
{
    private const string SamplePayload = """
    {
      "id": "evt_abc",
      "entity": "event",
      "account_id": "acc_X",
      "event": "payment.captured",
      "contains": ["payment"],
      "payload": {
        "payment": {
          "entity": { "id": "pay_123", "amount": 50000 }
        }
      },
      "created_at": 1700000000
    }
    """;

    [Fact]
    public void HasEntity_ReturnsTrue_WhenPresent()
    {
        var env = Build();
        env.HasEntity("payment").Should().BeTrue();
        env.HasEntity("PAYMENT").Should().BeTrue(); // case-insensitive
    }

    [Fact]
    public void HasEntity_ReturnsFalse_WhenAbsent()
    {
        var env = Build();
        env.HasEntity("subscription").Should().BeFalse();
        env.HasEntity("").Should().BeFalse();
        env.HasEntity(null!).Should().BeFalse();
    }

    [Fact]
    public void TryGetEntity_ReturnsEntityObject_WhenPresent()
    {
        var env = Build();
        var entity = env.TryGetEntity("payment");
        entity.ValueKind.Should().Be(JsonValueKind.Object);
        entity.GetProperty("id").GetString().Should().Be("pay_123");
        entity.GetProperty("amount").GetInt32().Should().Be(50000);
    }

    [Fact]
    public void TryGetEntity_ReturnsDefault_WhenAbsent()
    {
        var env = Build();
        var entity = env.TryGetEntity("subscription");
        entity.ValueKind.Should().Be(JsonValueKind.Undefined);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void TryGetEntity_ReturnsDefault_ForNullOrBlankName(string? name)
    {
        var env = Build();
        var entity = env.TryGetEntity(name!);
        entity.ValueKind.Should().Be(JsonValueKind.Undefined);
    }

    [Fact]
    public void Record_PreservesAllFields()
    {
        var env = Build();
        env.Id.Should().Be("evt_abc");
        env.Event.Should().Be("payment.captured");
        env.AccountId.Should().Be("acc_X");
        env.Contains.Should().ContainSingle().And.Contain("payment");
        env.Signature.Should().Be("sig_xyz");
        env.RawBody.Should().Contain("payload");
    }

    private static RazorpayEventEnvelope Build()
    {
        using var doc = JsonDocument.Parse(SamplePayload);
        var root = doc.RootElement;
        // Clone the JsonElement so it survives disposal of the JsonDocument.
        using var payloadDoc = JsonDocument.Parse(root.GetProperty("payload").GetRawText());
        var payload = payloadDoc.RootElement.Clone();
        return new RazorpayEventEnvelope(
            Id: root.GetProperty("id").GetString()!,
            Event: root.GetProperty("event").GetString()!,
            AccountId: root.GetProperty("account_id").GetString(),
            Contains: new[] { "payment" },
            CreatedAt: DateTimeOffset.FromUnixTimeSeconds(root.GetProperty("created_at").GetInt64()),
            Payload: payload,
            RawBody: SamplePayload,
            Signature: "sig_xyz");
    }
}
