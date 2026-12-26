using E2EAnalytics.Api.Controllers;
using E2EAnalytics.Domain;
using E2EAnalytics.Persistence;
using E2EAnalytics.Collector;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Net;
using System.Text;

namespace E2EAnalytics.Tests;

public sealed class AnalyticsTests
{
    [Fact]
    public async Task Summary_ExcludesIgnoredTestsFromPassRate()
    {
        await using var db = CreateDb();
        db.TestBuilds.Add(new TestBuild { TeamCityBuildId = 42, BuildConfigurationId = "E2E", BuildNumber = "1", BuildStatus = "SUCCESS", FinishedAt = DateTimeOffset.UtcNow,
            TotalTests = 4, PassedTests = 2, FailedTests = 1, IgnoredTests = 1 });
        db.TestExecutions.AddRange(
            new TestExecution { TeamCityBuildId = 42, TeamCityTestOccurrenceId = "a", TestName = "a", Status = "SUCCESS" },
            new TestExecution { TeamCityBuildId = 42, TeamCityTestOccurrenceId = "b", TestName = "b", Status = "SUCCESS" },
            new TestExecution { TeamCityBuildId = 42, TeamCityTestOccurrenceId = "c", TestName = "c", Status = "FAILURE" },
            new TestExecution { TeamCityBuildId = 42, TeamCityTestOccurrenceId = "d", TestName = "d", Status = "IGNORED" });
        await db.SaveChangesAsync();

        var result = Assert.IsType<OkObjectResult>(await new AnalyticsController(db).Summary(24));
        using var json = System.Text.Json.JsonDocument.Parse(System.Text.Json.JsonSerializer.Serialize(result.Value));
        Assert.Equal(66.67, json.RootElement.GetProperty("testPassRate").GetDouble());
        Assert.Equal(100, json.RootElement.GetProperty("buildSuccessRate").GetDouble());
        Assert.Equal(4, json.RootElement.GetProperty("totalTestExecutions").GetInt32());
    }

    [Fact]
    public void PersistenceModel_HasUniqueOccurrenceIndex()
    {
        using var db = CreateDb();
        var index = db.Model.FindEntityType(typeof(TestExecution))!.GetIndexes()
            .Single(x => x.Properties.Select(p => p.Name).SequenceEqual(["TeamCityBuildId", "TeamCityTestOccurrenceId"]));
        Assert.True(index.IsUnique);
    }

    [Fact]
    public async Task TeamCityClient_FollowsPagesAndKeepsOccurrenceIdAsString()
    {
        var handler = new StubHandler(request => request.RequestUri!.Query.Contains("page=2")
                ? "{\"build\":[{\"id\":18,\"number\":\"18\",\"status\":\"FAILURE\",\"finishDate\":\"20261226T110000+0000\",\"buildType\":{\"id\":\"E2E\",\"name\":\"Demo\"}}]}"
                : request.RequestUri.AbsolutePath.EndsWith("/builds")
                ? "{\"nextHref\":\"/app/rest/builds?page=2\",\"build\":[{\"id\":17,\"number\":\"17\",\"status\":\"SUCCESS\",\"finishDate\":\"20261226T100000+0000\",\"buildType\":{\"id\":\"E2E\",\"name\":\"Demo\"}}]}"
                : "{\"testOccurrence\":[{\"id\":\"occurrence-001\",\"name\":\"DemoFailure_ShouldFailWhenEnabled\",\"status\":\"FAILURE\",\"duration\":12}]}" );
        var client = new TeamCityClient(new HttpClient(handler) { BaseAddress = new Uri("http://teamcity:8111/") });
        var builds = await client.GetCompletedBuildsAsync("E2E", DateTimeOffset.UtcNow.AddDays(-1), CancellationToken.None);
        var tests = await client.GetTestOccurrencesAsync(18, CancellationToken.None);
        Assert.Equal(2, builds.Count);
        Assert.Equal("occurrence-001", tests.Single().Id);
        Assert.Equal(12, tests.Single().DurationMs);
    }

    private static AnalyticsDbContext CreateDb() => new(new DbContextOptionsBuilder<AnalyticsDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    private sealed class StubHandler(Func<HttpRequestMessage, string> json) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(json(request), Encoding.UTF8, "application/json") });
    }
}
