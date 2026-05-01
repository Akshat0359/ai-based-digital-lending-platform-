using System.Text.Json;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Abstractions.Repositories.Lending;
using VelocityCredit.Application.Abstractions.Repositories.Payments;
using VelocityCredit.Application.Payments.WebhookHandlers;
using VelocityCredit.Domain.Entities.Admin;
using VelocityCredit.Domain.Entities.Lending;
using VelocityCredit.Domain.Entities.Payments;
using VelocityCredit.Domain.Enums;
using VelocityCredit.Domain.ValueObjects;
using Xunit;

namespace VelocityCredit.UnitTests.Application.Payments.WebhookHandlers;

/// <summary>Tests for the 3 transfer handlers (Phase 02 §12.1).</summary>
public class TransferHandlersTests
{
    private readonly Mock<IUnitOfWork> _uow = new();
    private readonly Mock<IDisbursementTransferRepository> _transfers = new();
    private readonly Mock<VelocityCredit.Application.Abstractions.Repositories.Admin.IMerchantFundingLedgerRepository> _ledger = new();

    public TransferHandlersTests()
    {
        _uow.SetupGet(u => u.DisbursementTransfers).Returns(_transfers.Object);
        _uow.SetupGet(u => u.MerchantFundingLedger).Returns(_ledger.Object);
    }

    private static (RazorpayEventEnvelope env, JsonElement payload) BuildTransferEnvelope(
        string evt, string transferId, string? utr = null, string? failure = null)
    {
        var entity = new Dictionary<string, object?>
        {
            ["id"] = transferId,
            ["amount"] = 5000_00,
            ["created_at"] = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
        };
        if (utr is not null) entity["utr"] = utr;
        if (failure is not null) entity["error"] = new Dictionary<string, object?> { ["description"] = failure };
        var raw = JsonSerializer.Serialize(new
        {
            id = "evt", entity = "event", @event = evt,
            contains = new[] { "transfer" },
            payload = new { transfer = new { entity } },
        });
        var doc = JsonDocument.Parse(raw);
        var env = global::VelocityCredit.Infrastructure.Services.Razorpay.WebhookDispatcher
            .ParseEnvelope(doc.RootElement, raw, "sig");
        return (env, env.TryGetEntity("transfer"));
    }

    private static WebhookEvent NewRecord(string evt) =>
        WebhookEvent.Receive("evt", evt, "acc", "{}", "sig", DateTime.UtcNow);

    private static DisbursementTransfer NewTransfer(DisbursementStatus status = DisbursementStatus.Processing) =>
        new()
        {
            Id = Guid.NewGuid(),
            LoanId = Guid.NewGuid(),
            BorrowerId = Guid.NewGuid(),
            Amount = 5000m,
            BeneficiaryName = "Test",
            BeneficiaryAccountNumber = "0001",
            BeneficiaryIfsc = "HDFC0000001",
            Status = status,
            RazorpayTransferId = "tfr_1",
            InitiatedAt = DateTime.UtcNow,
        };

    // ── transfer.processed ────────────────────────────────────────────────────

    [Fact]
    public async Task Processed_marks_transfer_completed_with_utr()
    {
        var t = NewTransfer();
        var (env, p) = BuildTransferEnvelope("transfer.processed", "tfr_1", utr: "UTR123");
        _transfers.Setup(r => r.GetByRazorpayTransferIdAsync("tfr_1", default)).ReturnsAsync(t);

        var h = new TransferProcessedHandler(_uow.Object, NullLogger<TransferProcessedHandler>.Instance);
        var r = await h.HandleAsync(NewRecord("transfer.processed"), env, p, default);

        r.Outcome.Should().Be(HandlerOutcome.Processed);
        t.Status.Should().Be(DisbursementStatus.Completed);
        t.UtrNumber.Should().Be("UTR123");
        t.Source.Should().Be(DisbursementSource.Webhook);

        // Phase 02 §12.1, §16.1 — ledger row must be appended.
        _ledger.Verify(l => l.AddAsync(
                It.Is<MerchantFundingLedger>(row =>
                    row.Direction == FundingDirection.Disbursement
                    && row.Amount == 5000m
                    && row.RelatedDisbursementTransferId == t.Id
                    && row.ReferenceId == "tfr_1"
                    && row.SignedAmount == -5000m),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task Processed_does_not_double_post_ledger_on_replay()
    {
        var t = NewTransfer();
        var (env, p) = BuildTransferEnvelope("transfer.processed", "tfr_1", utr: "UTR123");
        _transfers.Setup(r => r.GetByRazorpayTransferIdAsync("tfr_1", default)).ReturnsAsync(t);

        // First time: no existing ledger row.
        _ledger.Setup(l => l.GetByReferenceAsync(
                It.IsAny<string>(), "tfr_1", It.IsAny<CancellationToken>()))
            .ReturnsAsync((MerchantFundingLedger?)null);

        var h = new TransferProcessedHandler(_uow.Object, NullLogger<TransferProcessedHandler>.Instance);
        await h.HandleAsync(NewRecord("transfer.processed"), env, p, default);
        _ledger.Verify(l => l.AddAsync(It.IsAny<MerchantFundingLedger>(), It.IsAny<CancellationToken>()),
            Times.Once);

        // Second pass simulates a redelivery — the existing row short-circuits the AddAsync.
        var existing = MerchantFundingLedger.RecordDisbursement(
            DateTime.UtcNow, 5000m, t.Id, "RazorpayWebhook:transfer.processed", "tfr_1", null);
        _ledger.Setup(l => l.GetByReferenceAsync(
                It.IsAny<string>(), "tfr_1", It.IsAny<CancellationToken>()))
            .ReturnsAsync(existing);
        // The transfer is now Completed so the handler will skip overall (replay path).
        await h.HandleAsync(NewRecord("transfer.processed"), env, p, default);
        _ledger.Verify(l => l.AddAsync(It.IsAny<MerchantFundingLedger>(), It.IsAny<CancellationToken>()),
            Times.Once); // unchanged
    }

    [Fact]
    public async Task Processed_skips_when_utr_missing()
    {
        var (env, p) = BuildTransferEnvelope("transfer.processed", "tfr_1", utr: null);
        var h = new TransferProcessedHandler(_uow.Object, NullLogger<TransferProcessedHandler>.Instance);
        var r = await h.HandleAsync(NewRecord("transfer.processed"), env, p, default);
        r.Outcome.Should().Be(HandlerOutcome.Skipped);
    }

    [Fact]
    public async Task Processed_skips_unknown_transfer()
    {
        var (env, p) = BuildTransferEnvelope("transfer.processed", "tfr_404", utr: "U");
        _transfers.Setup(r => r.GetByRazorpayTransferIdAsync("tfr_404", default)).ReturnsAsync((DisbursementTransfer?)null);
        var h = new TransferProcessedHandler(_uow.Object, NullLogger<TransferProcessedHandler>.Instance);
        var r = await h.HandleAsync(NewRecord("transfer.processed"), env, p, default);
        r.Outcome.Should().Be(HandlerOutcome.Skipped);
    }

    [Fact]
    public async Task Processed_idempotent_when_already_completed()
    {
        var t = NewTransfer(DisbursementStatus.Completed);
        var (env, p) = BuildTransferEnvelope("transfer.processed", "tfr_1", utr: "U");
        _transfers.Setup(r => r.GetByRazorpayTransferIdAsync("tfr_1", default)).ReturnsAsync(t);
        var h = new TransferProcessedHandler(_uow.Object, NullLogger<TransferProcessedHandler>.Instance);
        var r = await h.HandleAsync(NewRecord("transfer.processed"), env, p, default);
        r.Outcome.Should().Be(HandlerOutcome.Skipped);
    }

    [Fact]
    public async Task Processed_skips_when_transfer_failed_out_of_order()
    {
        var t = NewTransfer(DisbursementStatus.Failed);
        var (env, p) = BuildTransferEnvelope("transfer.processed", "tfr_1", utr: "U");
        _transfers.Setup(r => r.GetByRazorpayTransferIdAsync("tfr_1", default)).ReturnsAsync(t);
        var h = new TransferProcessedHandler(_uow.Object, NullLogger<TransferProcessedHandler>.Instance);
        var r = await h.HandleAsync(NewRecord("transfer.processed"), env, p, default);
        r.Outcome.Should().Be(HandlerOutcome.Skipped);
        r.SkipReason.Should().Contain("Out-of-order");
    }

    // ── transfer.failed ───────────────────────────────────────────────────────

    [Fact]
    public async Task Failed_marks_transfer_failed_with_reason()
    {
        var t = NewTransfer();
        var (env, p) = BuildTransferEnvelope("transfer.failed", "tfr_1", failure: "Insufficient funds");
        _transfers.Setup(r => r.GetByRazorpayTransferIdAsync("tfr_1", default)).ReturnsAsync(t);
        var h = new TransferFailedHandler(_uow.Object, NullLogger<TransferFailedHandler>.Instance);
        var r = await h.HandleAsync(NewRecord("transfer.failed"), env, p, default);
        r.Outcome.Should().Be(HandlerOutcome.Processed);
        t.Status.Should().Be(DisbursementStatus.Failed);
        t.FailureReason.Should().Contain("Insufficient");
    }

    [Fact]
    public async Task Failed_idempotent_when_already_failed()
    {
        var t = NewTransfer(DisbursementStatus.Failed);
        var (env, p) = BuildTransferEnvelope("transfer.failed", "tfr_1", failure: "x");
        _transfers.Setup(r => r.GetByRazorpayTransferIdAsync("tfr_1", default)).ReturnsAsync(t);
        var h = new TransferFailedHandler(_uow.Object, NullLogger<TransferFailedHandler>.Instance);
        var r = await h.HandleAsync(NewRecord("transfer.failed"), env, p, default);
        r.Outcome.Should().Be(HandlerOutcome.Skipped);
    }

    [Fact]
    public async Task Failed_uses_default_reason_when_payload_lacks_one()
    {
        var t = NewTransfer();
        var (env, p) = BuildTransferEnvelope("transfer.failed", "tfr_1", failure: null);
        _transfers.Setup(r => r.GetByRazorpayTransferIdAsync("tfr_1", default)).ReturnsAsync(t);
        var h = new TransferFailedHandler(_uow.Object, NullLogger<TransferFailedHandler>.Instance);
        var r = await h.HandleAsync(NewRecord("transfer.failed"), env, p, default);
        r.Outcome.Should().Be(HandlerOutcome.Processed);
        t.FailureReason.Should().Be("Razorpay transfer failed");
    }

    // ── transfer.reversed ─────────────────────────────────────────────────────

    [Fact]
    public async Task Reversed_transitions_completed_to_reversed()
    {
        var t = NewTransfer(DisbursementStatus.Completed);
        var (env, p) = BuildTransferEnvelope("transfer.reversed", "tfr_1", failure: "bank reversal");
        _transfers.Setup(r => r.GetByRazorpayTransferIdAsync("tfr_1", default)).ReturnsAsync(t);
        var h = new TransferReversedHandler(_uow.Object, NullLogger<TransferReversedHandler>.Instance);
        var r = await h.HandleAsync(NewRecord("transfer.reversed"), env, p, default);
        r.Outcome.Should().Be(HandlerOutcome.Processed);
        t.Status.Should().Be(DisbursementStatus.Reversed);
    }

    [Fact]
    public async Task Reversed_skips_when_not_completed()
    {
        var t = NewTransfer(DisbursementStatus.Processing);
        var (env, p) = BuildTransferEnvelope("transfer.reversed", "tfr_1");
        _transfers.Setup(r => r.GetByRazorpayTransferIdAsync("tfr_1", default)).ReturnsAsync(t);
        var h = new TransferReversedHandler(_uow.Object, NullLogger<TransferReversedHandler>.Instance);
        var r = await h.HandleAsync(NewRecord("transfer.reversed"), env, p, default);
        r.Outcome.Should().Be(HandlerOutcome.Skipped);
    }

    [Fact]
    public async Task Reversed_idempotent_when_already_reversed()
    {
        var t = NewTransfer(DisbursementStatus.Reversed);
        var (env, p) = BuildTransferEnvelope("transfer.reversed", "tfr_1");
        _transfers.Setup(r => r.GetByRazorpayTransferIdAsync("tfr_1", default)).ReturnsAsync(t);
        var h = new TransferReversedHandler(_uow.Object, NullLogger<TransferReversedHandler>.Instance);
        var r = await h.HandleAsync(NewRecord("transfer.reversed"), env, p, default);
        r.Outcome.Should().Be(HandlerOutcome.Skipped);
    }
}
