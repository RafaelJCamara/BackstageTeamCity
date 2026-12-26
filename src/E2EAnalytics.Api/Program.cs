using E2EAnalytics.Persistence;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);
var cs = builder.Configuration.GetConnectionString("Analytics") ?? throw new InvalidOperationException("ConnectionStrings:Analytics is required.");
builder.Services.AddDbContext<AnalyticsDbContext>(o => o.UseSqlServer(cs, sql => sql.EnableRetryOnFailure(8)));
builder.Services.AddHealthChecks().AddDbContextCheck<AnalyticsDbContext>("sqlserver");
builder.Services.AddControllers();
var app = builder.Build();
app.MapHealthChecks("/health");
app.MapControllers();
app.Run();

public partial class Program;
