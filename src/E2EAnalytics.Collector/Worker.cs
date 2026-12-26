using E2EAnalytics.Domain;
using E2EAnalytics.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace E2EAnalytics.Collector;

public sealed class Worker(IServiceScopeFactory scopes, TeamCityClient teamCity, IOptions<TeamCityOptions> options,
    ILogger<Worker> logger) : BackgroundService
{
    private readonly TeamCityOptions _settings = options.Value;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogInformation("TeamCity collector started for {ConfigurationCount} build configurations", _settings.BuildConfigurationIds.Length);
        while (!stoppingToken.IsCancellationRequested)
        {
            try { await CollectOnceAsync(stoppingToken); }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception ex) { logger.LogError(ex, "Collection cycle failed; it will retry on the next cycle"); }
            await Task.Delay(TimeSpan.FromSeconds(_settings.PollingIntervalSeconds), stoppingToken);
        }
    }

    public async Task CollectOnceAsync(CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AnalyticsDbContext>();
        await EnsureDatabaseAsync(db, ct);
        var lastFinished = await db.TestBuilds.MaxAsync(x => (DateTimeOffset?)x.FinishedAt, ct);
        var since = (lastFinished ?? DateTimeOffset.UtcNow.AddHours(-_settings.InitialLookbackHours)).AddMinutes(-_settings.OverlapMinutes);
        foreach (var configId in _settings.BuildConfigurationIds)
        {
            var builds = await teamCity.GetCompletedBuildsAsync(configId, since, ct);
            foreach (var build in builds.OrderBy(x => x.FinishedAt))
            {
                var occurrences = await teamCity.GetTestOccurrencesAsync(build.Id, ct);
                await PersistBuildAsync(db, build, occurrences, ct);
                logger.LogInformation("Collected TeamCity build {BuildId} ({ConfigurationId}) with {TestCount} test occurrences", build.Id, configId, occurrences.Count);
            }
        }
    }

    private static async Task EnsureDatabaseAsync(AnalyticsDbContext db, CancellationToken ct)
    {
        var delay = TimeSpan.FromSeconds(2);
        while (true)
        {
            try { await db.Database.MigrateAsync(ct); return; }
            catch (Exception) when (!ct.IsCancellationRequested)
            {
                await Task.Delay(delay, ct);
                delay = TimeSpan.FromSeconds(Math.Min(delay.TotalSeconds * 2, 30));
            }
        }
    }

    private static async Task PersistBuildAsync(AnalyticsDbContext db, TeamCityBuild source, IReadOnlyList<TeamCityTest> tests, CancellationToken ct)
    {
        var strategy = db.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async () =>
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            var build = await db.TestBuilds.SingleOrDefaultAsync(x => x.TeamCityBuildId == source.Id, ct);
            if (build is null)
            {
                build = new TestBuild { TeamCityBuildId = source.Id, BuildConfigurationId = source.ConfigurationId, BuildNumber = source.Number, BuildStatus = source.Status, FinishedAt = source.FinishedAt };
                db.TestBuilds.Add(build);
            }
            build.BuildConfigurationId = source.ConfigurationId;
            build.BuildNumber = source.Number;
            build.BuildStatus = source.Status;
            build.StartedAt = source.StartedAt;
            build.FinishedAt = source.FinishedAt;
            build.BuildUrl = source.WebUrl;
            foreach (var test in tests)
            {
                var existing = await db.TestExecutions.SingleOrDefaultAsync(x => x.TeamCityBuildId == source.Id && x.TeamCityTestOccurrenceId == test.Id, ct);
                if (existing is null) db.TestExecutions.Add(new TestExecution { TeamCityBuildId = source.Id, TeamCityTestOccurrenceId = test.Id, TestName = test.Name, Status = test.Status, DurationMs = test.DurationMs });
                else { existing.TestName = test.Name; existing.Status = test.Status; existing.DurationMs = test.DurationMs; }
            }
            build.TotalTests = source.Total ?? tests.Count;
            build.PassedTests = source.Passed ?? tests.Count(x => x.Status == "SUCCESS");
            build.FailedTests = source.Failed ?? tests.Count(x => x.Status == "FAILURE");
            build.IgnoredTests = source.Ignored ?? tests.Count(x => x.Status == "IGNORED");
            build.MutedTests = source.Muted ?? tests.Count(x => x.Status == "MUTED");
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        });
    }
}
