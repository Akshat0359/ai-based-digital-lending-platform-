using FluentAssertions;
using FluentValidation.TestHelper;
using VelocityCredit.Application.AI.Queries.SendChatMessage;
using VelocityCredit.Application.AI.Validators;
using VelocityCredit.Contracts.AI;
using Xunit;

namespace VelocityCredit.UnitTests.Application.AI.Validators;

[Trait("Category", "Unit")]
[Trait("Feature", "AI")]
[Trait("Validator", "SendChatMessageQuery")]
public class SendChatMessageQueryValidatorTests
{
    private readonly SendChatMessageQueryValidator _validator = new();

    [Fact]
    public void Valid_Query_PassesValidation()
    {
        var query = new SendChatMessageQuery("user-1", "Hello, world!", null, null);

        var result = _validator.TestValidate(query);
        result.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void Empty_UserId_Fails()
    {
        var query = new SendChatMessageQuery("", "Hello", null, null);

        var result = _validator.TestValidate(query);
        result.ShouldHaveValidationErrorFor(x => x.UserId);
    }

    [Fact]
    public void Empty_Message_Fails()
    {
        var query = new SendChatMessageQuery("user-1", "", null, null);

        var result = _validator.TestValidate(query);
        result.ShouldHaveValidationErrorFor(x => x.Message);
    }

    [Fact]
    public void Message_ExceedsMaxLength_Fails()
    {
        var longMessage = new string('A', 4001);
        var query = new SendChatMessageQuery("user-1", longMessage, null, null);

        var result = _validator.TestValidate(query);
        result.ShouldHaveValidationErrorFor(x => x.Message);
    }

    [Fact]
    public void Message_AtMaxLength_Passes()
    {
        var message = new string('A', 4000);
        var query = new SendChatMessageQuery("user-1", message, null, null);

        var result = _validator.TestValidate(query);
        result.ShouldNotHaveValidationErrorFor(x => x.Message);
    }

    [Theory]
    [InlineData("My Aadhaar is 234567890123")]
    [InlineData("Number: 912345678901")]
    public void Message_ContainingAadhaarPattern_Fails(string message)
    {
        var query = new SendChatMessageQuery("user-1", message, null, null);

        var result = _validator.TestValidate(query);
        result.ShouldHaveValidationErrorFor(x => x.Message)
            .WithErrorMessage("Message must not contain Aadhaar-like patterns.");
    }

    [Theory]
    [InlineData("123456789012")]  // starts with 1, not valid Aadhaar
    [InlineData("Some regular message about loans")]
    public void Message_WithoutAadhaarPattern_Passes(string message)
    {
        var query = new SendChatMessageQuery("user-1", message, null, null);

        var result = _validator.TestValidate(query);
        result.ShouldNotHaveValidationErrorFor(x => x.Message);
    }

    [Fact]
    public void History_ExceedsLimit_Fails()
    {
        var history = Enumerable.Range(0, 101)
            .Select(i => new ChatHistoryItem { Role = "user", Content = $"msg {i}" })
            .ToList();
        var query = new SendChatMessageQuery("user-1", "Hello", null, history);

        var result = _validator.TestValidate(query);
        result.ShouldHaveValidationErrorFor(x => x.History);
    }

    [Fact]
    public void History_AtLimit_Passes()
    {
        var history = Enumerable.Range(0, 100)
            .Select(i => new ChatHistoryItem { Role = "user", Content = $"msg {i}" })
            .ToList();
        var query = new SendChatMessageQuery("user-1", "Hello", null, history);

        var result = _validator.TestValidate(query);
        result.ShouldNotHaveValidationErrorFor(x => x.History);
    }

    [Fact]
    public void NullHistory_Passes()
    {
        var query = new SendChatMessageQuery("user-1", "Hello", null, null);

        var result = _validator.TestValidate(query);
        result.ShouldNotHaveValidationErrorFor(x => x.History);
    }
}
