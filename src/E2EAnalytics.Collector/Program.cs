using E2EAnalytics.Collector;
using E2EAnalytics.Persistence;
using Microsoft.EntityFrameworkCore;

var builder = Host.CreateApplicationBuilder(args);
builder.Configuration["TeamCity:AccessToken"] = Environment.GetEnvironmentVariable("TEAMCITY_TOKEN") ?? string.Empty;
builder.Services.AddOptions<TeamCityOptions>()
    .Bind(builder.Configuration.GetSection(TeamCityOptions.SectionName))
    .Validate(x => Uri.TryCreate(x.BaseUrl, UriKind.Absolute, out _), "TeamCity:BaseUrl must be an absolute URL.")
    .Validate(x => x.PollingIntervalSeconds >= 10, "TeamCity:PollingIntervalSeconds must be at least 10.")
    .Validate(x => x.BuildConfigurationIds.Length > 0, "Configure at least one TeamCity build configuration ID.")
    .Validate(x => !string.IsNullOrWhiteSpace(x.AccessToken), "TEAMCITY_TOKEN is required.")
    .ValidateOnStart();

var connectionString = builder.Configuration.GetConnectionString("Analytics") ?? throw new InvalidOperationException("ConnectionStrings:Analytics is required.");
builder.Services.AddDbContext<AnalyticsDbContext>(o => o.UseSqlServer(connectionString, sql => sql.EnableRetryOnFailure(8)));
builder.Services.AddTransient<RetryHandler>();
builder.Services.AddHttpClient<TeamCityClient>((sp, client) =>
{
    var config = sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<TeamCityOptions>>().Value;
    client.BaseAddress = new Uri(config.BaseUrl.TrimEnd('/') + "/");
    client.DefaultRequestHeaders.Accept.ParseAdd("application/json");
    client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", config.AccessToken);
    client.Timeout = TimeSpan.FromSeconds(60);
}).AddHttpMessageHandler<RetryHandler>();
builder.Services.AddHostedService<Worker>();
await builder.Build().RunAsync();
