namespace VelocityCredit.Infrastructure.Options;

public class BackgroundJobOptions
{
    public const string SectionName = "BackgroundJobs";

    public EmiStatusUpdateOptions EmiStatusUpdate { get; set; } = new();
    public StalePaymentCleanupOptions StalePaymentCleanup { get; set; } = new();
    public NotificationProcessorOptions NotificationProcessor { get; set; } = new();
    public EmiReminderOptions EmiReminder { get; set; } = new();
    public DisbursementPollingOptions DisbursementPolling { get; set; } = new();

    /// <summary>Phase 02 §16.1 — daily merchant-balance snapshot job.</summary>
    public BalanceSnapshotOptions BalanceSnapshot { get; set; } = new();

    /// <summary>Phase 02 §13.3 — refund reconciliation safety net.</summary>
    public RefundReconcileOptions RefundReconcile { get; set; } = new();

    /// <summary>Phase 02 §11.7 — stuck e-mandate detection.</summary>
    public MandateStuckOptions MandateStuck { get; set; } = new();
}

public class EmiStatusUpdateOptions
{
    public bool Enabled { get; set; } = true;
    public string RunAtUtc { get; set; } = "00:30";
}

public class StalePaymentCleanupOptions
{
    public bool Enabled { get; set; } = true;
    public int IntervalMinutes { get; set; } = 15;
    public int StaleThresholdMinutes { get; set; } = 20;
}

public class NotificationProcessorOptions
{
    public bool Enabled { get; set; } = true;
    public int IntervalSeconds { get; set; } = 30;
    public int BatchSize { get; set; } = 50;
}

public class EmiReminderOptions
{
    public bool Enabled { get; set; } = true;
    public string RunAtUtc { get; set; } = "09:00";
    public int ReminderDaysBefore { get; set; } = 3;
}

public class DisbursementPollingOptions
{
    public bool Enabled { get; set; } = true;
    public int IntervalMinutes { get; set; } = 30;
}

/// <summary>Phase 02 §16.1 — daily merchant-balance snapshot.</summary>
public class BalanceSnapshotOptions
{
    public bool Enabled { get; set; } = true;
    /// <summary>UTC time-of-day to run, "HH:mm". Default 00:15.</summary>
    public string RunAtUtc { get; set; } = "00:15";
}

/// <summary>Phase 02 §13.3 — sweep refunds in <c>Pending</c> for too long.</summary>
public class RefundReconcileOptions
{
    public bool Enabled { get; set; } = true;
    /// <summary>How often to sweep. Default hourly.</summary>
    public int IntervalMinutes { get; set; } = 60;
    /// <summary>Refunds <c>Pending</c> for longer than this are polled. Default 24 h.</summary>
    public int PendingThresholdHours { get; set; } = 24;
}

/// <summary>Phase 02 §11.7 — stuck e-mandate detection.</summary>
public class MandateStuckOptions
{
    public bool Enabled { get; set; } = true;
    /// <summary>How often to sweep. Default hourly.</summary>
    public int IntervalMinutes { get; set; } = 60;
    /// <summary>Mandates stuck in <c>Created</c> longer than this are flagged. Default 24 h.</summary>
    public int StuckThresholdHours { get; set; } = 24;
}
