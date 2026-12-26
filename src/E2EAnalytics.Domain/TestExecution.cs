namespace E2EAnalytics.Domain;

public sealed class TestExecution
{
    public long Id { get; set; }
    public required string TeamCityTestOccurrenceId { get; set; }
    public long TeamCityBuildId { get; set; }
    public required string TestName { get; set; }
    public required string Status { get; set; }
    public long? DurationMs { get; set; }
    public TestBuild? Build { get; set; }
}
