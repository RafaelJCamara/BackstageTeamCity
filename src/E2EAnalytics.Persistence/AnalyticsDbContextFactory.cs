using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace E2EAnalytics.Persistence;

public sealed class AnalyticsDbContextFactory : IDesignTimeDbContextFactory<AnalyticsDbContext>
{
    public AnalyticsDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<AnalyticsDbContext>()
            .UseSqlServer("Server=localhost;Database=E2EAnalytics;User Id=sa;Password=DesignTimeOnly_123!;TrustServerCertificate=True")
            .Options;
        return new AnalyticsDbContext(options);
    }
}
