using System.Globalization;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Net.Http.Json;

namespace E2EAnalytics.Collector;

public sealed record TeamCityBuild(long Id, string Number, string Status, DateTimeOffset? StartedAt,
    DateTimeOffset FinishedAt, string? WebUrl, string ConfigurationId, string ConfigurationName,
    int? Total, int? Passed, int? Failed, int? Ignored, int? Muted);
public sealed record TeamCityTest(string Id, string Name, string Status, long? DurationMs);

public sealed class TeamCityClient(HttpClient http)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<IReadOnlyList<TeamCityBuild>> GetCompletedBuildsAsync(string configurationId, DateTimeOffset since, CancellationToken ct)
    {
        var utc = since.ToUniversalTime();
        var teamCityDate = utc.ToString("yyyyMMdd'T'HHmmss", CultureInfo.InvariantCulture) + utc.ToString("zzz", CultureInfo.InvariantCulture).Replace(":", string.Empty);
        var locator = $"buildType:(id:{Uri.EscapeDataString(configurationId)}),state:finished,finishDate:{teamCityDate},count:100";
        var uri = $"app/rest/builds?locator={Uri.EscapeDataString(locator)}&fields=nextHref,build(id,number,status,state,startDate,finishDate,webUrl,buildType(id,name),testOccurrences(count,passed,failed,ignored,muted))";
        var result = new List<TeamCityBuild>();
        while (uri is not null)
        {
            var page = await GetAsync<BuildPage>(uri, ct);
            foreach (var item in page.Build ?? [])
            {
                if (!TryDate(item.FinishDate, out var finished)) continue;
                TryDate(item.StartDate, out var started);
                result.Add(new TeamCityBuild(item.Id, item.Number ?? item.Id.ToString(CultureInfo.InvariantCulture),
                    item.Status ?? "UNKNOWN", started == default ? null : started, finished, item.WebUrl,
                    item.BuildType?.Id ?? configurationId, item.BuildType?.Name ?? configurationId,
                    item.TestOccurrences?.Count, item.TestOccurrences?.Passed, item.TestOccurrences?.Failed,
                    item.TestOccurrences?.Ignored, item.TestOccurrences?.Muted));
            }
            uri = page.NextHref;
        }
        return result;
    }

    public async Task<IReadOnlyList<TeamCityTest>> GetTestOccurrencesAsync(long buildId, CancellationToken ct)
    {
        var uri = $"app/rest/testOccurrences?locator={Uri.EscapeDataString($"build:(id:{buildId}),count:1000")}&fields=nextHref,testOccurrence(id,name,status,duration)";
        var result = new List<TeamCityTest>();
        while (uri is not null)
        {
            var page = await GetAsync<TestPage>(uri, ct);
            foreach (var item in page.TestOccurrence ?? [])
                result.Add(new TeamCityTest(item.Id ?? $"{item.Name}:{result.Count}", item.Name ?? "(unnamed test)", item.Status ?? "UNKNOWN", item.Duration));
            uri = page.NextHref;
        }
        return result;
    }

    private async Task<T> GetAsync<T>(string pathOrUrl, CancellationToken ct)
    {
        var requestUri = Uri.TryCreate(pathOrUrl, UriKind.Absolute, out var absolute) ? absolute : new Uri(http.BaseAddress!, pathOrUrl);
        using var response = await http.GetAsync(requestUri, ct);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<T>(JsonOptions, ct) ?? throw new InvalidDataException("TeamCity returned an empty response.");
    }

    private static bool TryDate(string? value, out DateTimeOffset date)
    {
        if (DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out date)) return true;
        return DateTimeOffset.TryParseExact(value, "yyyyMMdd'T'HHmmsszzz", CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out date);
    }

    private sealed class BuildPage { public string? NextHref { get; set; } public BuildDto[]? Build { get; set; } }
    private sealed class BuildDto
    {
        public long Id { get; set; } public string? Number { get; set; } public string? Status { get; set; }
        public string? StartDate { get; set; } public string? FinishDate { get; set; } public string? WebUrl { get; set; }
        public BuildTypeDto? BuildType { get; set; } public CountersDto? TestOccurrences { get; set; }
    }
    private sealed class BuildTypeDto { public string? Id { get; set; } public string? Name { get; set; } }
    private sealed class CountersDto { public int? Count { get; set; } public int? Passed { get; set; } public int? Failed { get; set; } public int? Ignored { get; set; } public int? Muted { get; set; } }
    private sealed class TestPage { public string? NextHref { get; set; } public TestDto[]? TestOccurrence { get; set; } }
    private sealed class TestDto { public string? Id { get; set; } public string? Name { get; set; } public string? Status { get; set; } public long? Duration { get; set; } }
}
