namespace SkyApi.Worker;

public class FailureMonitoringOptions
{
    public const string SectionName = "FailureMonitoring";

    public int[] RetryDelaysMinutes { get; set; } = Array.Empty<int>();
    public int PollingIntervalSeconds { get; set; }
    public int StaleProcessingTimeoutMinutes { get; set; }
    public TimeSpan WindowStartTime { get; set; }
    public TimeSpan WindowEndTime { get; set; }
    public string TimeZoneId { get; set; } = string.Empty;
}
