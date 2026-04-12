using System.Threading;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Abstractions.Repositories;
using VelocityCredit.Application.Admin.Queries.GetPermissions;
using VelocityCredit.Domain.Entities.Identity;
using VelocityCredit.UnitTests.TestHelpers.Fixtures;
using FluentAssertions;
using Microsoft.Extensions.Logging;
using Moq;
using Xunit;

namespace VelocityCredit.UnitTests.Application.Admin.Queries;

[Trait("Category", "Unit")]
[Trait("Feature", "Admin")]
public class GetPermissionsQueryHandlerTests
{
    [Theory, AutoMoqData]
    public async Task Handle_ShouldReturnMappedPermissions(Guid permissionId, string permissionName)
    {
        // Arrange
        var permission = new ApplicationPermission
        {
            Id = permissionId,
            Name = permissionName,
            NormalizedName = permissionName.ToUpperInvariant(),
            Description = "description",
            CreatedAtUtc = DateTime.UtcNow,
            RowVersion = new byte[] { 1, 2, 3 }
        };

        var permissionRepositoryMock = new Mock<IPermissionRepository>();
        permissionRepositoryMock
            .Setup(repo => repo.GetAllAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[] { permission });

        var unitOfWorkMock = new Mock<IUnitOfWork>();
        unitOfWorkMock.Setup(unit => unit.Permissions).Returns(permissionRepositoryMock.Object);

        var loggerMock = new Mock<ILogger<GetPermissionsQueryHandler>>();

        var handler = new GetPermissionsQueryHandler(unitOfWorkMock.Object, loggerMock.Object);
        var query = new GetPermissionsQuery();

        // Act
        var result = await handler.Handle(query, CancellationToken.None);

        // Assert
        var dto = result.Should().ContainSingle().Subject;
        dto.Id.Should().Be(permissionId);
        dto.Name.Should().Be(permissionName);
        dto.Description.Should().Be(permission.Description);
    }
}
