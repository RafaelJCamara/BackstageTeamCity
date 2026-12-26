namespace E2EAnalytics.Collector;

public sealed class TeamCityOptions
{
    public const string SectionName = "TeamCity";
    public string BaseUrl { get; set; } = "http://teamcity:8111";
    public int PollingIntervalSeconds { get; set; } = 300;
    public int InitialLookbackHours { get; set; } = 168;
    public int OverlapMinutes { get; set; } = 15;
    public string[] BuildConfigurationIds { get; set; } = [];
    public string AccessToken { get; set; } = string.Empty;
}
