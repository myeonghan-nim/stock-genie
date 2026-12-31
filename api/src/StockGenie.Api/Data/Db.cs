using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace StockGenie.Api.Data;

public sealed class Db(DbContextOptions<Db> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<Stock> Stocks => Set<Stock>();
    public DbSet<Price> Prices => Set<Price>();
    public DbSet<FxRate> FxRates => Set<FxRate>();
    public DbSet<Prediction> Predictions => Set<Prediction>();
    public DbSet<NewsArticle> News => Set<NewsArticle>();
    public DbSet<Portfolio> Portfolios => Set<Portfolio>();
    public DbSet<PortfolioTag> PortfolioTags => Set<PortfolioTag>();
    public DbSet<Holding> Holdings => Set<Holding>();

    protected override void ConfigureConventions(ModelConfigurationBuilder conventions)
    {
        // Plain numeric keeps the scale a price was written with: 28385 stays 28385, not 28385.0000.
        conventions.Properties<decimal>().HaveColumnType("numeric");
        conventions.Properties<Currency>().HaveConversion<string>();
    }

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.Entity<User>().HasIndex(u => u.Username).IsUnique();
        model.Entity<Stock>().HasIndex(s => s.Code).IsUnique();
        model.Entity<Price>().HasKey(p => new { p.StockId, p.Date });
        model.Entity<FxRate>().HasKey(r => new { r.IsVirtual, r.Date });
        model.Entity<Prediction>().HasKey(p => new { p.StockId, p.BaseDate });
        model.Entity<NewsArticle>().HasIndex(n => n.Title).IsUnique();
        model.Entity<Portfolio>().HasOne<User>().WithMany().HasForeignKey(p => p.UserId);
        model.Entity<PortfolioTag>().HasKey(t => new { t.PortfolioId, t.Name });
        model.Entity<Holding>().HasOne(h => h.Stock).WithMany().OnDelete(DeleteBehavior.Restrict);
        model.Entity<Holding>().Property(h => h.Category).HasConversion(
            category => category.ToString().ToLowerInvariant(),
            text => Enum.Parse<HoldingCategory>(text, ignoreCase: true));

        foreach (var entity in model.Model.GetEntityTypes())
        {
            entity.SetTableName(SnakeCase(entity.GetTableName()!));
            foreach (var property in entity.GetProperties())
                property.SetColumnName(SnakeCase(property.Name));
        }
    }

    private static string SnakeCase(string name) => JsonNamingPolicy.SnakeCaseLower.ConvertName(name);
}

/// <summary>Used only by the <c>dotnet ef</c> tool, which writes migrations without a database.</summary>
public sealed class DesignTimeDbFactory : IDesignTimeDbContextFactory<Db>
{
    public Db CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<Db>().UseNpgsql("Host=unused").Options);
}
