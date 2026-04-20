using FluentAssertions;
using MediatR;
using Microsoft.Extensions.Logging;
using Moq;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Abstractions.Repositories.Lending;
using VelocityCredit.Application.Lending.Commands.Borrower;
using VelocityCredit.Application.Lending.Events;
using VelocityCredit.Domain.Abstractions;
using VelocityCredit.Domain.Entities.Lending;
using VelocityCredit.Domain.Enums;
using VelocityCredit.UnitTests.TestHelpers.Builders;
using Xunit;

namespace VelocityCredit.UnitTests.Application.Lending.Commands;

[Trait("Category", "Unit")]
[Trait("Feature", "Lending.Bureau")]
public class RunBureauCheckCommandHandlerTests
{
    private static readonly DateTime FixedNow = new(2026, 4, 19, 12, 0, 0, DateTimeKind.Utc);

    private sealed class FakeTimeProvider : ITimeProvider
    {
        public DateTime UtcNow { get; set; } = FixedNow;
    }

    private sealed record TestContext(
        Mock<IUnitOfWork> UoW,
        Mock<IBorrowerRepository> BorrowerRepo,
        Mock<IBureauCheckHistoryRepository> HistoryRepo,
        Mock<IBureauService> BureauService,
        Mock<IPublisher> Publisher,
        FakeTimeProvider Clock,
        IBureauCheckLock Lock);

    /// <summary>Test-only no-op lock: always grants the lease immediately and releases on dispose.</summary>
    private sealed class NoopBureauCheckLock : IBureauCheckLock
    {
        public Task<IAsyncDisposable> AcquireAsync(Guid borrowerId, CancellationToken cancellationToken = default)
            => Task.FromResult<IAsyncDisposable>(new NoopReleaser());

        private sealed class NoopReleaser : IAsyncDisposable
        {
            public ValueTask DisposeAsync() => ValueTask.CompletedTask;
        }
    }

    private static TestContext MakeContext(Borrower borrower)
    {
        var borrowerRepo = new Mock<IBorrowerRepository>();
        borrowerRepo.Setup(r => r.GetByUserIdAsync(borrower.UserId, It.IsAny<CancellationToken>()))
                    .ReturnsAsync(borrower);
        borrowerRepo.Setup(r => r.GetByIdAsync(borrower.Id, It.IsAny<CancellationToken>()))
                    .ReturnsAsync(borrower);

        var historyRepo = new Mock<IBureauCheckHistoryRepository>();

        var uow = new Mock<IUnitOfWork>();
        uow.Setup(u => u.Borrowers).Returns(borrowerRepo.Object);
        uow.Setup(u => u.BureauCheckHistory).Returns(historyRepo.Object);

        return new TestContext(
            uow,
            borrowerRepo,
            historyRepo,
            new Mock<IBureauService>(),
            new Mock<IPublisher>(),
            new FakeTimeProvider(),
            new NoopBureauCheckLock());
    }

    private static RunBureauCheckCommandHandler BuildHandler(TestContext ctx, Guid currentUserId)
    {
        var currentUser = new Mock<ICurrentUser>();
        currentUser.Setup(u => u.UserId).Returns(currentUserId.ToString());
        currentUser.Setup(u => u.IsAuthenticated).Returns(true);

        return new RunBureauCheckCommandHandler(
            ctx.UoW.Object,
            ctx.BureauService.Object,
            ctx.Publisher.Object,
            ctx.Clock,
            ctx.Lock,
            currentUser.Object,
            new Mock<ILogger<RunBureauCheckCommandHandler>>().Object);
    }

    private static Borrower BuildEligibleBorrower(Guid? userId = null) =>
        new BorrowerBuilder()
            .WithUserId(userId ?? Guid.NewGuid())
            .WithPanNumber("ABCDE1234F")
            .WithKycStatus(KycStatus.Submitted)
            .WithCibilScore(null)
            .Build();

    private static BureauCheckResult SuccessResult(int score = 720) => new()
    {
        Score = score,
        Source = BureauScoreSource.Mock,
        ProviderReference = "MOCK-xyz",
        CheckedAtUtc = FixedNow,
        Validity = TimeSpan.FromDays(90),
        RawResponseJson = "{}",
    };

    // ── Happy path ────────────────────────────────────────────────────────────

    [Fact]
    public async Task Handle_HappyPath_AppliesScoreWritesHistoryAndPublishesEvent()
    {
        var borrower = BuildEligibleBorrower();
        var ctx = MakeContext(borrower);
        ctx.BureauService
            .Setup(s => s.FetchScoreAsync(It.IsAny<BureauCheckRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(SuccessResult(725));

        var result = await BuildHandler(ctx, borrower.UserId)
            .Handle(new RunBureauCheckCommand(borrower.Id), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value!.Score.Should().Be(725);
        result.Value!.FromCache.Should().BeFalse();

        borrower.CibilScore.Should().Be(725);
        borrower.CibilScoreSource.Should().Be(BureauScoreSource.Mock);
        borrower.CibilScoreCheckedAtUtc.Should().Be(FixedNow);
        borrower.CibilScoreExpiresAtUtc.Should().Be(FixedNow.AddDays(90));
        borrower.CibilScoreProviderReference.Should().Be("MOCK-xyz");

        ctx.BorrowerRepo.Verify(r => r.UpdateAsync(
            borrower, borrower.RowVersion, It.IsAny<CancellationToken>()), Times.Once);
        ctx.HistoryRepo.Verify(r => r.AddAsync(
            It.Is<BureauCheckHistory>(h => h.IsSuccess && h.Score == 725),
            It.IsAny<CancellationToken>()), Times.Once);
        ctx.UoW.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
        ctx.Publisher.Verify(p => p.Publish(
            It.IsAny<BureauCheckCompletedEvent>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    // ── Cache short-circuit ───────────────────────────────────────────────────

    [Fact]
    public async Task Handle_CachedValidScore_ShortCircuitsWithoutProviderCall()
    {
        var borrower = BuildEligibleBorrower();
        borrower.ApplyBureauScore(
            700, BureauScoreSource.Bureau, FixedNow.AddDays(-1),
            TimeSpan.FromDays(90), "PRIOR-REF");

        var ctx = MakeContext(borrower);

        var result = await BuildHandler(ctx, borrower.UserId)
            .Handle(new RunBureauCheckCommand(borrower.Id, Force: false), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value!.FromCache.Should().BeTrue();
        result.Value!.Score.Should().Be(700);

        ctx.BureauService.Verify(s => s.FetchScoreAsync(
            It.IsAny<BureauCheckRequest>(), It.IsAny<CancellationToken>()), Times.Never);
        ctx.HistoryRepo.Verify(r => r.AddAsync(
            It.IsAny<BureauCheckHistory>(), It.IsAny<CancellationToken>()), Times.Never);
        ctx.Publisher.Verify(p => p.Publish(
            It.IsAny<BureauCheckCompletedEvent>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Handle_Force_BypassesCacheEvenWhenValid()
    {
        var borrower = BuildEligibleBorrower();
        borrower.ApplyBureauScore(
            700, BureauScoreSource.Bureau, FixedNow.AddDays(-1),
            TimeSpan.FromDays(90), "PRIOR-REF");

        var ctx = MakeContext(borrower);
        ctx.BureauService
            .Setup(s => s.FetchScoreAsync(It.IsAny<BureauCheckRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(SuccessResult(800));

        var result = await BuildHandler(ctx, borrower.UserId)
            .Handle(
                new RunBureauCheckCommand(borrower.Id, Force: true, AllowAnyBorrower: true),
                CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value!.FromCache.Should().BeFalse();
        borrower.CibilScore.Should().Be(800);
        ctx.BureauService.Verify(s => s.FetchScoreAsync(
            It.IsAny<BureauCheckRequest>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    // ── Pre-conditions ────────────────────────────────────────────────────────

    [Fact]
    public async Task Handle_MissingPan_ReturnsFailureWithoutContactingProvider()
    {
        var borrower = new BorrowerBuilder()
            .WithPanNumber(string.Empty)
            .WithKycStatus(KycStatus.Submitted)
            .Build();
        var ctx = MakeContext(borrower);

        var result = await BuildHandler(ctx, borrower.UserId)
            .Handle(new RunBureauCheckCommand(borrower.Id), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Should().Contain("PAN");
        ctx.BureauService.Verify(s => s.FetchScoreAsync(
            It.IsAny<BureauCheckRequest>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Handle_KycPending_Rejected()
    {
        var borrower = new BorrowerBuilder()
            .WithPanNumber("ABCDE1234F")
            .WithKycStatus(KycStatus.Pending)
            .Build();
        var ctx = MakeContext(borrower);

        var result = await BuildHandler(ctx, borrower.UserId)
            .Handle(new RunBureauCheckCommand(borrower.Id), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Should().Contain("KYC");
    }

    [Fact]
    public async Task Handle_NonOwningCaller_Rejected()
    {
        var borrower = BuildEligibleBorrower();
        var ctx = MakeContext(borrower);

        // Caller's own user id does not match borrower.UserId → LoadOwnBorrowerAsync returns null.
        var otherUserId = Guid.NewGuid();
        var result = await BuildHandler(ctx, otherUserId)
            .Handle(new RunBureauCheckCommand(borrower.Id), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Should().Contain("Borrower");
    }

    // ── Failure paths ─────────────────────────────────────────────────────────

    [Fact]
    public async Task Handle_ProviderThrows_AppendsFailureHistoryAndReturnsFailure()
    {
        var borrower = BuildEligibleBorrower();
        var ctx = MakeContext(borrower);
        ctx.BureauService
            .Setup(s => s.FetchScoreAsync(It.IsAny<BureauCheckRequest>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new BureauCheckException(
                BureauCheckFailureReason.ProviderUnavailable, "bureau down"));

        var result = await BuildHandler(ctx, borrower.UserId)
            .Handle(new RunBureauCheckCommand(borrower.Id), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();

        // Borrower state must NOT have changed.
        borrower.CibilScore.Should().BeNull();
        borrower.CibilScoreSource.Should().BeNull();

        ctx.HistoryRepo.Verify(r => r.AddAsync(
            It.Is<BureauCheckHistory>(h =>
                !h.IsSuccess &&
                h.FailureReason == BureauCheckFailureReason.ProviderUnavailable),
            It.IsAny<CancellationToken>()), Times.Once);
        ctx.UoW.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
        ctx.Publisher.Verify(p => p.Publish(
            It.IsAny<BureauCheckCompletedEvent>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Handle_ProviderReturnsOutOfBandScore_TreatedAsInvalidScoreFailure()
    {
        var borrower = BuildEligibleBorrower();
        var ctx = MakeContext(borrower);
        ctx.BureauService
            .Setup(s => s.FetchScoreAsync(It.IsAny<BureauCheckRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new BureauCheckResult
            {
                Score = 1200, // out-of-band
                Source = BureauScoreSource.Bureau,
                ProviderReference = "REF",
                CheckedAtUtc = FixedNow,
                Validity = TimeSpan.FromDays(90),
            });

        var result = await BuildHandler(ctx, borrower.UserId)
            .Handle(new RunBureauCheckCommand(borrower.Id), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        borrower.CibilScore.Should().BeNull();

        ctx.HistoryRepo.Verify(r => r.AddAsync(
            It.Is<BureauCheckHistory>(h =>
                !h.IsSuccess &&
                h.FailureReason == BureauCheckFailureReason.InvalidScore),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    // ── Concurrent-refresh deduplication ──────────────────────────────────────

    [Fact]
    public async Task Handle_TwoConcurrentRefreshesForSameBorrower_OnlyHitsProviderOnce()
    {
        // Arrange — a single borrower with no cached score. Two handlers
        // (separate scopes) share one IBureauCheckLock and one bureau
        // service. The first handler to enter the locked region must block
        // the second; once the first writes the fresh score, the second
        // should re-check the cache inside the lock and short-circuit.
        var borrower = BuildEligibleBorrower();

        var borrowerRepo = new Mock<IBorrowerRepository>();
        borrowerRepo.Setup(r => r.GetByUserIdAsync(borrower.UserId, It.IsAny<CancellationToken>()))
                    .ReturnsAsync(borrower);
        borrowerRepo.Setup(r => r.GetByIdAsync(borrower.Id, It.IsAny<CancellationToken>()))
                    .ReturnsAsync(borrower);

        var historyRepo = new Mock<IBureauCheckHistoryRepository>();
        var uow = new Mock<IUnitOfWork>();
        uow.Setup(u => u.Borrowers).Returns(borrowerRepo.Object);
        uow.Setup(u => u.BureauCheckHistory).Returns(historyRepo.Object);

        // Gate the provider response so we can hold the first call inside
        // the lock while the second caller is queued.
        var release = new TaskCompletionSource<BureauCheckResult>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var bureauCalls = 0;
        var bureauService = new Mock<IBureauService>();
        bureauService
            .Setup(s => s.FetchScoreAsync(It.IsAny<BureauCheckRequest>(), It.IsAny<CancellationToken>()))
            .Returns(async (BureauCheckRequest _, CancellationToken __) =>
            {
                Interlocked.Increment(ref bureauCalls);
                return await release.Task.ConfigureAwait(false);
            });

        var publisher = new Mock<IPublisher>();
        var clock = new FakeTimeProvider();

        // A real in-memory lock impl identical to the production one — keep
        // the test in the same file to avoid coupling to Infrastructure.
        var sharedLock = new InMemoryLock();

        var currentUser = new Mock<ICurrentUser>();
        currentUser.Setup(u => u.UserId).Returns(borrower.UserId.ToString());
        currentUser.Setup(u => u.IsAuthenticated).Returns(true);

        RunBureauCheckCommandHandler NewHandler() => new(
            uow.Object,
            bureauService.Object,
            publisher.Object,
            clock,
            sharedLock,
            currentUser.Object,
            new Mock<ILogger<RunBureauCheckCommandHandler>>().Object);

        // Act — launch both handlers; the first reaches the provider and
        // awaits the TCS, the second waits on the lock.
        var t1 = NewHandler().Handle(
            new RunBureauCheckCommand(borrower.Id), CancellationToken.None);

        // Wait until the first handler is actually awaiting the provider
        // before starting the second one. We poll on the observed call
        // count to avoid a timing-only assertion.
        var spinIterations = 0;
        while (Volatile.Read(ref bureauCalls) == 0 && spinIterations++ < 200)
            await Task.Delay(10);
        Volatile.Read(ref bureauCalls).Should().Be(1,
            because: "the first handler should have entered the provider call before the second starts");

        var t2 = NewHandler().Handle(
            new RunBureauCheckCommand(borrower.Id), CancellationToken.None);

        // Release the provider so the first handler can complete, apply
        // the score to the borrower, and drop the lock.
        release.SetResult(new BureauCheckResult
        {
            Score = 735,
            Source = BureauScoreSource.Mock,
            ProviderReference = "MOCK-dedup",
            CheckedAtUtc = FixedNow,
            Validity = TimeSpan.FromDays(90),
            RawResponseJson = "{}",
        });

        var r1 = await t1;
        var r2 = await t2;

        // Assert — both callers succeed; only one provider call is made;
        // the second caller returns the cached result that the first just
        // wrote.
        r1.IsSuccess.Should().BeTrue();
        r1.Value!.FromCache.Should().BeFalse();
        r1.Value!.Score.Should().Be(735);

        r2.IsSuccess.Should().BeTrue();
        r2.Value!.FromCache.Should().BeTrue(
            because: "the second concurrent caller must see the just-written cached score and skip the provider");
        r2.Value!.Score.Should().Be(735);

        Volatile.Read(ref bureauCalls).Should().Be(1,
            because: "the provider must be hit exactly once per borrower across concurrent refreshes");
        historyRepo.Verify(r => r.AddAsync(
            It.Is<BureauCheckHistory>(h => h.IsSuccess),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    /// <summary>
    /// Minimal in-memory <see cref="IBureauCheckLock"/> mirror kept in the
    /// unit-test project so the dedup test does not take a dependency on
    /// <c>VelocityCredit.Infrastructure</c>.
    /// </summary>
    private sealed class InMemoryLock : IBureauCheckLock
    {
        private readonly System.Collections.Concurrent.ConcurrentDictionary<Guid, SemaphoreSlim> _gates = new();

        public async Task<IAsyncDisposable> AcquireAsync(Guid borrowerId, CancellationToken cancellationToken = default)
        {
            var gate = _gates.GetOrAdd(borrowerId, static _ => new SemaphoreSlim(1, 1));
            await gate.WaitAsync(cancellationToken);
            return new Releaser(gate);
        }

        private sealed class Releaser : IAsyncDisposable
        {
            private readonly SemaphoreSlim _gate;
            private int _disposed;
            public Releaser(SemaphoreSlim gate) => _gate = gate;
            public ValueTask DisposeAsync()
            {
                if (Interlocked.Exchange(ref _disposed, 1) == 0)
                    _gate.Release();
                return ValueTask.CompletedTask;
            }
        }
    }
}
