using E2EAnalytics.Persistence;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace E2EAnalytics.Api.Controllers;

[ApiController]
[Route("api/analytics")]
public sealed class AnalyticsController(AnalyticsDbContext db) : ControllerBase
{
    [HttpGet("summary")]
    public async Task<IActionResult> Summary([FromQuery] int hours = 24, CancellationToken ct = default)
    {
        var since = Since(hours);
        var builds = db.TestBuilds.AsNoTracking().Where(x => x.FinishedAt >= since);
        var executions = db.TestExecutions.AsNoTracking().Where(x => x.Build!.FinishedAt >= since);
        var buildTotal = await builds.CountAsync(ct);
        var succeeded = await builds.CountAsync(x => x.BuildStatus == "SUCCESS", ct);
        var failedBuilds = await builds.CountAsync(x => x.BuildStatus == "FAILURE", ct);
        var totalTests = await executions.CountAsync(ct);
        var passed = await executions.CountAsync(x => x.Status == "SUCCESS", ct);
        var failed = await executions.CountAsync(x => x.Status == "FAILURE", ct);
        var ignored = await executions.CountAsync(x => x.Status == "IGNORED", ct);
        var rate = passed + failed == 0 ? 0 : Math.Round((double)passed / (passed + failed) * 100, 2);
        return Ok(new { totalBuilds = buildTotal, successfulBuilds = succeeded, failedBuilds, totalTestExecutions = totalTests,
            passedTests = passed, failedTests = failed, ignoredTests = ignored, testPassRate = rate,
            buildSuccessRate = buildTotal == 0 ? 0 : Math.Round((double)succeeded / buildTotal * 100, 2) });
    }

    [HttpGet("pipelines")]
    public async Task<IActionResult> Pipelines([FromQuery] int hours = 168, CancellationToken ct = default)
    {
        var since = Since(hours);
        var items = await db.TestBuilds.AsNoTracking().Where(x => x.FinishedAt >= since)
            .GroupBy(x => x.BuildConfigurationId)
            .Select(g => new { configurationId = g.Key, totalBuilds = g.Count(), latestBuild = g.OrderByDescending(x => x.FinishedAt).Select(x => new { x.BuildNumber, x.BuildStatus, x.FinishedAt, x.BuildUrl }).FirstOrDefault(), failedTestCount = g.Sum(x => x.FailedTests), passed = g.Sum(x => x.PassedTests), failed = g.Sum(x => x.FailedTests) })
            .OrderBy(x => x.configurationId).ToListAsync(ct);
        return Ok(items.Select(x => new { x.configurationId, x.latestBuild, x.totalBuilds, x.failedTestCount,
            testPassRate = x.passed + x.failed == 0 ? 0 : Math.Round((double)x.passed / (x.passed + x.failed) * 100, 2) }));
    }

    [HttpGet("timeseries")]
    public async Task<IActionResult> Timeseries([FromQuery] int hours = 168, CancellationToken ct = default)
    {
        var since = Since(hours);
        var rows = await db.TestBuilds.AsNoTracking().Where(x => x.FinishedAt >= since)
            .Select(x => new { x.FinishedAt, x.BuildStatus, x.TotalTests, x.PassedTests, x.FailedTests, x.IgnoredTests })
            .ToListAsync(ct);
        var intervalHours = hours <= 48 ? 1 : 24;
        var points = rows.GroupBy(x => new DateTimeOffset(x.FinishedAt.Year, x.FinishedAt.Month, x.FinishedAt.Day, x.FinishedAt.Hour / intervalHours * intervalHours, 0, 0, x.FinishedAt.Offset))
            .OrderBy(g => g.Key).Select(g => new { timestamp = g.Key, builds = g.Count(), successfulBuilds = g.Count(x => x.BuildStatus == "SUCCESS"), failedBuilds = g.Count(x => x.BuildStatus == "FAILURE"), totalTests = g.Sum(x => x.TotalTests), passedTests = g.Sum(x => x.PassedTests), failedTests = g.Sum(x => x.FailedTests), ignoredTests = g.Sum(x => x.IgnoredTests) });
        return Ok(points);
    }

    [HttpGet("failures")]
    public async Task<IActionResult> Failures([FromQuery] int hours = 168, [FromQuery] int limit = 100, CancellationToken ct = default)
    {
        var since = Since(hours);
        var items = await db.TestExecutions.AsNoTracking().Where(x => x.Status == "FAILURE" && x.Build!.FinishedAt >= since)
            .GroupBy(x => new { x.TestName, x.Build!.BuildConfigurationId })
            .Select(g => new { testName = g.Key.TestName, configurationId = g.Key.BuildConfigurationId, failureCount = g.Count(), latest = g.OrderByDescending(x => x.Build!.FinishedAt).Select(x => new { x.Status, x.DurationMs, buildNumber = x.Build!.BuildNumber, buildUrl = x.Build.BuildUrl, finishedAt = x.Build.FinishedAt }).FirstOrDefault() })
            .OrderByDescending(x => x.failureCount).ThenBy(x => x.testName).Take(Math.Clamp(limit, 1, 500)).ToListAsync(ct);
        return Ok(items.Select(x => new { x.testName, x.configurationId, x.failureCount, x.latest!.Status, x.latest.DurationMs, x.latest.buildNumber, x.latest.buildUrl }));
    }

    [HttpGet("tests")]
    public async Task<IActionResult> Tests([FromQuery] int hours = 720, [FromQuery] int limit = 1000, CancellationToken ct = default)
    {
        var since = Since(hours);
        var rows = await db.TestExecutions.AsNoTracking()
            .Where(x => x.Build!.FinishedAt >= since)
            .Select(x => new
            {
                x.TestName,
                configurationId = x.Build!.BuildConfigurationId,
                x.Status,
                x.DurationMs,
                lastSeen = x.Build.FinishedAt,
                buildNumber = x.Build.BuildNumber,
                buildUrl = x.Build.BuildUrl
            })
            .ToListAsync(ct);

        var items = rows.GroupBy(x => new { x.TestName, x.configurationId })
            .Select(g =>
            {
                var latest = g.OrderByDescending(x => x.lastSeen).First();
                return new
                {
                    testName = g.Key.TestName,
                    configurationId = g.Key.configurationId,
                    executionCount = g.Count(),
                    failureCount = g.Count(x => x.Status == "FAILURE"),
                    latest.Status,
                    latest.DurationMs,
                    latest.lastSeen,
                    latest.buildNumber,
                    latest.buildUrl
                };
            })
            .OrderByDescending(x => x.lastSeen)
            .ThenBy(x => x.testName)
            .Take(Math.Clamp(limit, 1, 5000))
            .ToList();

        return Ok(items);
    }

    [HttpGet("builds")]
    public async Task<IActionResult> Builds([FromQuery] int hours = 168, [FromQuery] int limit = 100, CancellationToken ct = default)
    {
        var since = Since(hours);
        var items = await db.TestBuilds.AsNoTracking().Where(x => x.FinishedAt >= since).OrderByDescending(x => x.FinishedAt).Take(Math.Clamp(limit, 1, 500))
            .Select(x => new { x.TeamCityBuildId, x.BuildConfigurationId, x.BuildNumber, x.BuildStatus, x.StartedAt, x.FinishedAt, x.BuildUrl, x.TotalTests, x.PassedTests, x.FailedTests, x.IgnoredTests, x.MutedTests })
            .ToListAsync(ct);
        return Ok(items);
    }

    private static DateTimeOffset Since(int hours) => DateTimeOffset.UtcNow.AddHours(-Math.Clamp(hours, 1, 8760));
}
