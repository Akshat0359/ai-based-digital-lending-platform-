using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Moq;
using VelocityCredit.Infrastructure.Services;
using Xunit;

namespace VelocityCredit.UnitTests.Infrastructure.Services;

[Trait("Category", "Unit")]
[Trait("Feature", "Correlation")]
public class CorrelationIdProviderTests
{
    [Fact]
    public void CorrelationId_NoHttpContext_ReturnsSameGuidAcrossMultipleAccesses()
    {
        // Arrange — no HttpContext (background job scenario)
        var accessor = new Mock<IHttpContextAccessor>();
        accessor.Setup(x => x.HttpContext).Returns((HttpContext?)null);
        var sut = new CorrelationIdProvider(accessor.Object);

        // Act
        var first = sut.CorrelationId;
        var second = sut.CorrelationId;
        var third = sut.CorrelationId;

        // Assert — same GUID returned every time within the scoped service lifetime
        first.Should().NotBeEmpty();
        second.Should().Be(first);
        third.Should().Be(first);
    }

    [Fact]
    public void CorrelationId_DifferentProviderInstances_ReturnDifferentGuids()
    {
        // Each scoped service instance generates its own correlation ID
        var accessor = new Mock<IHttpContextAccessor>();
        accessor.Setup(x => x.HttpContext).Returns((HttpContext?)null);

        var provider1 = new CorrelationIdProvider(accessor.Object);
        var provider2 = new CorrelationIdProvider(accessor.Object);

        provider1.CorrelationId.Should().NotBe(provider2.CorrelationId);
    }
}
