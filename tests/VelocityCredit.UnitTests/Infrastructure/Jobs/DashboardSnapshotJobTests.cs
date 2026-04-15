using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Moq;
using VelocityCredit.Infrastructure.Jobs;
using Xunit;

namespace VelocityCredit.UnitTests.Infrastructure.Jobs;

[Trait("Category", "Unit")]
[Trait("Feature", "Jobs")]
public class DashboardSnapshotJobTests
{
    [Fact]
    public void Constructor_DoesNotThrow()
    {
        var scopeFactory = new Mock<IServiceScopeFactory>();
        var logger = new Mock<ILogger<DashboardSnapshotJob>>();

        var job = new DashboardSnapshotJob(scopeFactory.Object, logger.Object);

        job.Should().NotBeNull();
    }
}
