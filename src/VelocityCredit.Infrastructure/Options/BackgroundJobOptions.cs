namespace VelocityCredit.Infrastructure.Options;

public class BackgroundJobOptions
{
    public const string SectionName = "BackgroundJobs";

    public EmiStatusUpdateOptions EmiStatusUpdate { get; set; } = new();
    public StalePaymentCleanupOptions StalePaymentCleanup { get; set; } = new();
    public NotificationProcessorOptions NotificationProcessor { get; set; } = new();
    public EmiReminderOptions EmiReminder { get; set; } = new();
    public DisbursementPollingOptions DisbursementPolling { get; set; } = new();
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
