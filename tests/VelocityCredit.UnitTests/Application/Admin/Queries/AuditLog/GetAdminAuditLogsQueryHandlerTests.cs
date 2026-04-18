using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Abstractions.Repositories;
using VelocityCredit.Application.Abstractions.Repositories.Admin;
using VelocityCredit.Application.Admin.Queries.AuditLog;
using VelocityCredit.Contracts.Admin;
using VelocityCredit.Domain.Entities.Admin;
using VelocityCredit.Domain.Entities.Identity;
using VelocityCredit.Domain.Enums;
using Xunit;

namespace VelocityCredit.UnitTests.Application.Admin.Queries.AuditLog;

/// <summary>
/// Unit tests covering the filter pushdown and batch user-lookup fixes in
/// <see cref="GetAdminAuditLogsQueryHandler"/>.
/// </summary>
[Trait("Category", "Unit")]
[Trait("Feature", "AuditLog")]
public class GetAdminAuditLogsQueryHandlerTests
{
    private static GetAdminAuditLogsQueryHandler BuildSut(
        out Mock<IAdminAuditLogRepository> auditRepo,
        out Mock<IUserRepository> userRepo,
        IReadOnlyList<AdminAuditLog>? items = null,
        int? totalCount = null)
    {
        auditRepo = new Mock<IAdminAuditLogRepository>();
        userRepo = new Mock<IUserRepository>();
        var uow = new Mock<IUnitOfWork>();

        items ??= Array.Empty<AdminAuditLog>();
        totalCount ??= items.Count;

        auditRepo.Setup(r => r.GetPagedAsync(
                It.IsAny<Guid?>(), It.IsAny<AdminAction?>(), It.IsAny<string?>(),
                It.IsAny<DateTimeOffset?>(), It.IsAny<DateTimeOffset?>(),
                It.IsAny<Guid?>(), It.IsAny<bool?>(),
                It.IsAny<int>(), It.IsAny<int>(),
                It.IsAny<CancellationToken>(),
                It.IsAny<Guid?>(), It.IsAny<IReadOnlyCollection<AdminAction>?>()))
            .ReturnsAsync(((IEnumerable<AdminAuditLog>)items, totalCount.Value));

        userRepo.Setup(r => r.GetByIdsAsync(
                It.IsAny<IReadOnlyCollection<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Array.Empty<ApplicationUser>());

        uow.Setup(u => u.AdminAuditLogs).Returns(auditRepo.Object);
        uow.Setup(u => u.Users).Returns(userRepo.Object);

        return new GetAdminAuditLogsQueryHandler(
            uow.Object,
            NullLogger<GetAdminAuditLogsQueryHandler>.Instance);
    }

    [Fact]
    public async Task Handle_EntityIdFilter_IsPushedIntoRepository()
    {
        var sut = BuildSut(out var repo, out _);
        var entityId = Guid.NewGuid();

        var query = new GetAdminAuditLogsQuery(
            Page: 1, PageSize: 20,
            AdminUserId: null, Action: null,
            EntityType: "LoanApplication", EntityId: entityId,
            From: null, To: null, Severity: null);

        await sut.Handle(query, CancellationToken.None);

        repo.Verify(r => r.GetPagedAsync(
            It.IsAny<Guid?>(), It.IsAny<AdminAction?>(), It.IsAny<string?>(),
            It.IsAny<DateTimeOffset?>(), It.IsAny<DateTimeOffset?>(),
            It.IsAny<Guid?>(), It.IsAny<bool?>(),
            1, 20,
            It.IsAny<CancellationToken>(),
            entityId,
            null), Times.Once);
    }

    [Fact]
    public async Task Handle_SeverityFilter_IsTranslatedToActionSet()
    {
        var sut = BuildSut(out var repo, out _);

        var query = new GetAdminAuditLogsQuery(
            Page: 1, PageSize: 20,
            AdminUserId: null, Action: null,
            EntityType: null, EntityId: null,
            From: null, To: null,
            Severity: AuditSeverity.Critical);

        await sut.Handle(query, CancellationToken.None);

        repo.Verify(r => r.GetPagedAsync(
            It.IsAny<Guid?>(), It.IsAny<AdminAction?>(), It.IsAny<string?>(),
            It.IsAny<DateTimeOffset?>(), It.IsAny<DateTimeOffset?>(),
            It.IsAny<Guid?>(), It.IsAny<bool?>(),
            It.IsAny<int>(), It.IsAny<int>(),
            It.IsAny<CancellationToken>(),
            null,
            It.Is<IReadOnlyCollection<AdminAction>?>(a =>
                a != null
                && a.Contains(AdminAction.ApplicationRejected)
                && a.Contains(AdminAction.LoanDisbursed)
                && !a.Contains(AdminAction.NotificationRetried))),
            Times.Once);
    }

    [Fact]
    public async Task Handle_UsesBatchUserLookup_NotPerRowLookup()
    {
        var admin1 = Guid.NewGuid();
        var admin2 = Guid.NewGuid();
        var rows = new List<AdminAuditLog>
        {
            AdminAuditLog.Create(admin1, "admin1", AdminAction.KycVerified, "Kyc", Guid.NewGuid(),
                previousState: null, newState: null, reason: null, correlationId: Guid.NewGuid()),
            AdminAuditLog.Create(admin1, "admin1", AdminAction.ApplicationApproved, "LoanApplication", Guid.NewGuid(),
                previousState: null, newState: null, reason: null, correlationId: Guid.NewGuid()),
            AdminAuditLog.Create(admin2, "admin2", AdminAction.ApplicationRejected, "LoanApplication", Guid.NewGuid(),
                previousState: null, newState: null, reason: "n/a", correlationId: Guid.NewGuid()),
        };
        var sut = BuildSut(out _, out var userRepo, items: rows);

        var query = new GetAdminAuditLogsQuery(
            Page: 1, PageSize: 50,
            AdminUserId: null, Action: null,
            EntityType: null, EntityId: null,
            From: null, To: null, Severity: null);

        await sut.Handle(query, CancellationToken.None);

        userRepo.Verify(r => r.GetByIdsAsync(
            It.Is<IReadOnlyCollection<Guid>>(ids =>
                ids.Count == 2 && ids.Contains(admin1) && ids.Contains(admin2)),
            It.IsAny<CancellationToken>()), Times.Once);
        userRepo.Verify(r => r.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
    }
}
