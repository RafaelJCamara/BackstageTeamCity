namespace E2EAnalytics.Domain;

public sealed class TestBuild
{
    public long TeamCityBuildId { get; set; }
    public required string BuildConfigurationId { get; set; }
    public required string BuildNumber { get; set; }
    public required string BuildStatus { get; set; }
    public DateTimeOffset? StartedAt { get; set; }
    public DateTimeOffset FinishedAt { get; set; }
    public string? BuildUrl { get; set; }
    public int TotalTests { get; set; }
    public int PassedTests { get; set; }
    public int FailedTests { get; set; }
    public int IgnoredTests { get; set; }
    public int MutedTests { get; set; }
    public ICollection<TestExecution> TestExecutions { get; set; } = new List<TestExecution>();
}
