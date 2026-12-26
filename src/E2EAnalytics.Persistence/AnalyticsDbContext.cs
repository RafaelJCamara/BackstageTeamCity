using E2EAnalytics.Domain;
using Microsoft.EntityFrameworkCore;

namespace E2EAnalytics.Persistence;

public sealed class AnalyticsDbContext(DbContextOptions<AnalyticsDbContext> options) : DbContext(options)
{
    public DbSet<TestBuild> TestBuilds => Set<TestBuild>();
    public DbSet<TestExecution> TestExecutions => Set<TestExecution>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<TestBuild>(entity =>
        {
            entity.HasKey(x => x.TeamCityBuildId);
            entity.Property(x => x.TeamCityBuildId).ValueGeneratedNever();
            entity.Property(x => x.BuildConfigurationId).HasMaxLength(200).IsRequired();
            entity.Property(x => x.BuildNumber).HasMaxLength(100).IsRequired();
            entity.Property(x => x.BuildStatus).HasMaxLength(32).IsRequired();
            entity.Property(x => x.BuildUrl).HasMaxLength(2048);
            entity.HasIndex(x => x.FinishedAt);
            entity.HasIndex(x => x.BuildConfigurationId);
            entity.HasIndex(x => new { x.BuildStatus, x.FinishedAt });
        });
        modelBuilder.Entity<TestExecution>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.Property(x => x.TeamCityTestOccurrenceId).HasMaxLength(450).IsRequired();
            entity.Property(x => x.TestName).HasMaxLength(1000).IsRequired();
            entity.Property(x => x.Status).HasMaxLength(32).IsRequired();
            entity.HasIndex(x => new { x.TeamCityBuildId, x.TeamCityTestOccurrenceId }).IsUnique();
            entity.HasIndex(x => new { x.Status, x.TeamCityBuildId });
            entity.HasOne(x => x.Build).WithMany(x => x.TestExecutions).HasForeignKey(x => x.TeamCityBuildId).OnDelete(DeleteBehavior.Cascade);
        });
    }
}
