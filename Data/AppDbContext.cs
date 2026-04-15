using Microsoft.EntityFrameworkCore;
using PricingSystem.Models.Entities;

namespace PricingSystem.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<RuleEntity> Rules => Set<RuleEntity>();
    public DbSet<BulkJobEntity> BulkJobs => Set<BulkJobEntity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<RuleEntity>()
            .HasIndex(r => new { r.RuleType, r.Priority, r.IsActive });
    }
}
