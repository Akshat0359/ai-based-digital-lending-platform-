using FluentAssertions;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Abstractions.Repositories.Admin;
using VelocityCredit.Application.Common;
using VelocityCredit.Application.Common.Behaviors;
using VelocityCredit.Application.Common.Interfaces;
using VelocityCredit.Domain.Entities.Admin;
using VelocityCredit.Domain.Enums;
using Xunit;

namespace VelocityCredit.UnitTests.Application.Common.Behaviors;

// Test command types must be accessible for Moq's Castle proxy
internal sealed record TestAuditableCommand(
    Guid TargetEntityId,
    string? Reason = null)
    : IRequest<Result<Guid>>, IAuditableAdminCommand
{
    public AdminAction AuditAction => AdminAction.ReconciliationReportGenerated;
    public string TargetEntityType => "TestEntity";
}

internal sealed record TestNonAuditableCommand : IRequest<Result<Guid>>;

[Trait("Category", "Unit")]
[Trait("Feature", "Behaviors")]
public class AdminAuditBehaviourTests
{
    private readonly Mock<ICurrentUser> _currentUser = new();
    private readonly Mock<IStateSnapshotService> _stateSnapshot = new();
    private readonly Mock<IUnitOfWork> _unitOfWork = new();
    private readonly Mock<IServiceScopeFactory> _scopeFactory = new();
    private readonly Mock<ICorrelationIdProvider> _correlationId = new();
    private readonly Mock<IAdminAuditLogRepository> _auditLogRepo = new();

    private readonly Guid _adminUserId = Guid.NewGuid();
    private readonly Guid _correlationGuid = Guid.NewGuid();

    public AdminAuditBehaviourTests()
    {
        _currentUser.Setup(x => x.UserId).Returns(_adminUserId.ToString());
        _correlationId.Setup(x => x.CorrelationId).Returns(_correlationGuid);
        _unitOfWork.Setup(x => x.AdminAuditLogs).Returns(_auditLogRepo.Object);
        _unitOfWork.Setup(x => x.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);
    }

    private AdminAuditBehaviour<TRequest, TResponse> CreateSut<TRequest, TResponse>()
        where TRequest : IRequest<TResponse>
    {
        return new AdminAuditBehaviour<TRequest, TResponse>(
            _currentUser.Object,
            _stateSnapshot.Object,
            _unitOfWork.Object,
            _scopeFactory.Object,
            _correlationId.Object,
            NullLogger<AdminAuditBehaviour<TRequest, TResponse>>.Instance);
    }

    // ── Tests ─────────────────────────────────────────────────────────────────

    [Fact]
    public async Task Handle_NonAuditableCommand_PassesThrough()
    {
        var sut = CreateSut<TestNonAuditableCommand, Result<Guid>>();
        var expected = Result<Guid>.Success(Guid.NewGuid());

        var result = await sut.Handle(
            new TestNonAuditableCommand(),
            _ => Task.FromResult(expected),
            CancellationToken.None);

        result.Should().BeSameAs(expected);
        _auditLogRepo.Verify(
            x => x.AddAsync(It.IsAny<AdminAuditLog>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task Handle_AuditableCommand_Success_CreatesAuditLog()
    {
        var sut = CreateSut<TestAuditableCommand, Result<Guid>>();
        var entityId = Guid.NewGuid();
        var command = new TestAuditableCommand(entityId, "test reason");
        var expected = Result<Guid>.Success(entityId);

        AdminAuditLog? captured = null;
        _auditLogRepo
            .Setup(x => x.AddAsync(It.IsAny<AdminAuditLog>(), It.IsAny<CancellationToken>()))
            .Callback<AdminAuditLog, CancellationToken>((log, _) => captured = log);

        var result = await sut.Handle(
            command,
            _ => Task.FromResult(expected),
            CancellationToken.None);

        result.Should().BeSameAs(expected);
        captured.Should().NotBeNull();
        captured!.Action.Should().Be(AdminAction.ReconciliationReportGenerated);
        captured.TargetEntityType.Should().Be("TestEntity");
        captured.TargetEntityId.Should().Be(entityId);
        captured.IsSuccess.Should().BeTrue();
        captured.CorrelationId.Should().Be(_correlationGuid);

        _unitOfWork.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Handle_AuditableCommand_Success_CapturesBeforeAndAfterState()
    {
        var sut = CreateSut<TestAuditableCommand, Result<Guid>>();
        var entityId = Guid.NewGuid();
        var command = new TestAuditableCommand(entityId);

        var callCount = 0;
        _stateSnapshot
            .Setup(x => x.CaptureStateAsync("TestEntity", entityId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => callCount++ == 0 ? "{\"before\":true}" : "{\"after\":true}");

        AdminAuditLog? captured = null;
        _auditLogRepo
            .Setup(x => x.AddAsync(It.IsAny<AdminAuditLog>(), It.IsAny<CancellationToken>()))
            .Callback<AdminAuditLog, CancellationToken>((log, _) => captured = log);

        await sut.Handle(
            command,
            _ => Task.FromResult(Result<Guid>.Success(entityId)),
            CancellationToken.None);

        _stateSnapshot.Verify(
            x => x.CaptureStateAsync("TestEntity", entityId, It.IsAny<CancellationToken>()),
            Times.Exactly(2));

        captured.Should().NotBeNull();
        captured!.PreviousState.Should().Be("{\"before\":true}");
        captured.NewState.Should().Be("{\"after\":true}");
    }

    [Fact]
    public async Task Handle_AuditableCommand_Failure_CreatesFailureLogInSeparateScope()
    {
        var sut = CreateSut<TestAuditableCommand, Result<Guid>>();
        var entityId = Guid.NewGuid();
        var command = new TestAuditableCommand(entityId);

        var scopedUow = new Mock<IUnitOfWork>();
        var scopedRepo = new Mock<IAdminAuditLogRepository>();
        scopedUow.Setup(x => x.AdminAuditLogs).Returns(scopedRepo.Object);
        scopedUow.Setup(x => x.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var serviceProvider = new Mock<IServiceProvider>();
        serviceProvider
            .Setup(x => x.GetService(typeof(IUnitOfWork)))
            .Returns(scopedUow.Object);

        var scope = new Mock<IServiceScope>();
        scope.Setup(x => x.ServiceProvider).Returns(serviceProvider.Object);

        _scopeFactory.Setup(x => x.CreateScope()).Returns(scope.Object);

        AdminAuditLog? failureLog = null;
        scopedRepo
            .Setup(x => x.AddAsync(It.IsAny<AdminAuditLog>(), It.IsAny<CancellationToken>()))
            .Callback<AdminAuditLog, CancellationToken>((log, _) => failureLog = log);

        var act = () => sut.Handle(
            command,
            _ => throw new InvalidOperationException("Something went wrong"),
            CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>();

        failureLog.Should().NotBeNull();
        failureLog!.IsSuccess.Should().BeFalse();
        failureLog.ErrorMessage.Should().Be("Something went wrong");
    }

    [Fact]
    public async Task Handle_AuditableCommand_Failure_RethrowsOriginalException()
    {
        var sut = CreateSut<TestAuditableCommand, Result<Guid>>();
        var command = new TestAuditableCommand(Guid.NewGuid());

        SetupScopeFactory();

        var act = () => sut.Handle(
            command,
            _ => throw new ArgumentException("original error"),
            CancellationToken.None);

        (await act.Should().ThrowAsync<ArgumentException>())
            .WithMessage("original error");
    }

    [Fact]
    public async Task Handle_StateSnapshotFailure_DoesNotPreventExecution()
    {
        var sut = CreateSut<TestAuditableCommand, Result<Guid>>();
        var entityId = Guid.NewGuid();
        var command = new TestAuditableCommand(entityId);
        var expected = Result<Guid>.Success(entityId);

        _stateSnapshot
            .Setup(x => x.CaptureStateAsync(It.IsAny<string>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new Exception("snapshot failed"));

        var result = await sut.Handle(
            command,
            _ => Task.FromResult(expected),
            CancellationToken.None);

        result.Should().BeSameAs(expected);
        _auditLogRepo.Verify(
            x => x.AddAsync(It.IsAny<AdminAuditLog>(), It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task Handle_InvalidUserId_SkipsAuditAndPassesThrough()
    {
        // Arrange — override userId to be non-GUID
        _currentUser.Setup(x => x.UserId).Returns("not-a-guid");

        var sut = CreateSut<TestAuditableCommand, Result<Guid>>();
        var entityId = Guid.NewGuid();
        var command = new TestAuditableCommand(entityId);
        var expected = Result<Guid>.Success(entityId);

        // Act
        var result = await sut.Handle(
            command,
            _ => Task.FromResult(expected),
            CancellationToken.None);

        // Assert — audit log was NOT created; handler result passes through
        result.Should().BeSameAs(expected);
        _auditLogRepo.Verify(
            x => x.AddAsync(It.IsAny<AdminAuditLog>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task Handle_AuditableCommand_GuidEmptyTargetId_ResolvesFromResponse()
    {
        // Arrange — command targets Guid.Empty (a create operation)
        var createdEntityId = Guid.NewGuid();
        var command = new TestAuditableCommand(Guid.Empty); // create operation
        var response = Result<Guid>.Success(createdEntityId);

        var sut = CreateSut<TestAuditableCommand, Result<Guid>>();

        AdminAuditLog? captured = null;
        _auditLogRepo
            .Setup(x => x.AddAsync(It.IsAny<AdminAuditLog>(), It.IsAny<CancellationToken>()))
            .Callback<AdminAuditLog, CancellationToken>((log, _) => captured = log);

        // Act
        await sut.Handle(command, _ => Task.FromResult(response), CancellationToken.None);

        // Assert — the audit log should use the ID from the Result<Guid> response
        captured.Should().NotBeNull();
        captured!.TargetEntityId.Should().Be(createdEntityId);
    }

    [Fact]
    public async Task Handle_AuditableCommand_GuidEmptyTargetId_SkipsPreviousStateCapture()
    {
        // Arrange — create-operation command with Guid.Empty target
        var command = new TestAuditableCommand(Guid.Empty);
        var createdId = Guid.NewGuid();
        var response = Result<Guid>.Success(createdId);

        var sut = CreateSut<TestAuditableCommand, Result<Guid>>();

        // Act
        await sut.Handle(command, _ => Task.FromResult(response), CancellationToken.None);

        // Assert — previous state capture is skipped (no entity to snapshot yet)
        // but post-execution capture is attempted with the resolved ID
        _stateSnapshot.Verify(
            x => x.CaptureStateAsync("TestEntity", Guid.Empty, It.IsAny<CancellationToken>()),
            Times.Never);
        _stateSnapshot.Verify(
            x => x.CaptureStateAsync("TestEntity", createdId, It.IsAny<CancellationToken>()),
            Times.Once);
    }

    private void SetupScopeFactory()
    {
        var scopedUow = new Mock<IUnitOfWork>();
        var scopedRepo = new Mock<IAdminAuditLogRepository>();
        scopedUow.Setup(x => x.AdminAuditLogs).Returns(scopedRepo.Object);
        scopedUow.Setup(x => x.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var serviceProvider = new Mock<IServiceProvider>();
        serviceProvider.Setup(x => x.GetService(typeof(IUnitOfWork))).Returns(scopedUow.Object);

        var scope = new Mock<IServiceScope>();
        scope.Setup(x => x.ServiceProvider).Returns(serviceProvider.Object);

        _scopeFactory.Setup(x => x.CreateScope()).Returns(scope.Object);
    }
}
