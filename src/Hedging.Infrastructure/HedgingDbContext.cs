using Hedging.Application;
using Hedging.Domain.Curves;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Hedging.Infrastructure;

public sealed class SnapshotEntity
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "";
    public DateOnly ValuationDate { get; set; }
    public long Revision { get; set; }
    public List<CurveInputEntity> Inputs { get; set; } = [];
}

public sealed class CurveInputEntity
{
    public Guid SnapshotId { get; set; }
    public int TenorMonths { get; set; }
    public CurveInstrument Instrument { get; set; }
    public int ForwardStartMonths { get; set; }
    public double Quote { get; set; }
}

public sealed class TradeEntity
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "";
    public TradeType Type { get; set; }
    public double Notional { get; set; }
    public DateOnly StartDate { get; set; }
    public DateOnly MaturityDate { get; set; }
    public double FixedRate { get; set; }
    public double Strike { get; set; }
    public Hedging.Domain.Pricing.SwapDirection Direction { get; set; }
    public bool IsCap { get; set; }
    public double NormalVolatility { get; set; }
}

public sealed class PortfolioEntity
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "";
    public List<PortfolioTradeEntity> Trades { get; set; } = [];
}

public sealed class PortfolioTradeEntity
{
    public Guid PortfolioId { get; set; }
    public Guid TradeId { get; set; }
}

public sealed class HedgingDbContext(DbContextOptions<HedgingDbContext> options) : DbContext(options)
{
    public DbSet<SnapshotEntity> MarketDataSnapshots => Set<SnapshotEntity>();
    public DbSet<CurveInputEntity> CurveInputs => Set<CurveInputEntity>();
    public DbSet<TradeEntity> Trades => Set<TradeEntity>();
    public DbSet<PortfolioEntity> Portfolios => Set<PortfolioEntity>();
    public DbSet<PortfolioTradeEntity> PortfolioTrades => Set<PortfolioTradeEntity>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.Entity<SnapshotEntity>(entity =>
        {
            entity.HasKey(row => row.Id);
            entity.Property(row => row.Id).ValueGeneratedNever();
            entity.Property(row => row.Name).HasMaxLength(200).IsRequired();
            entity.Property(row => row.Revision).IsConcurrencyToken();
            entity.HasMany(row => row.Inputs).WithOne().HasForeignKey(row => row.SnapshotId).OnDelete(DeleteBehavior.Cascade);
        });
        model.Entity<CurveInputEntity>(entity =>
        {
            entity.HasKey(row => new { row.SnapshotId, row.TenorMonths });
            entity.ToTable("CurveInputs", table => table.HasCheckConstraint("CK_CurveInputs_Tenor", "[TenorMonths] > 0 AND [ForwardStartMonths] >= 0 AND [ForwardStartMonths] < [TenorMonths]"));
        });
        model.Entity<TradeEntity>(entity =>
        {
            entity.HasKey(row => row.Id);
            entity.Property(row => row.Id).ValueGeneratedNever();
            entity.Property(row => row.Name).HasMaxLength(200).IsRequired();
            entity.ToTable("Trades", table =>
            {
                table.HasCheckConstraint("CK_Trades_Notional", "[Notional] > 0");
                table.HasCheckConstraint("CK_Trades_Dates", "[MaturityDate] > [StartDate]");
                table.HasCheckConstraint("CK_Trades_Volatility", "[NormalVolatility] >= 0");
            });
        });
        model.Entity<PortfolioEntity>(entity =>
        {
            entity.HasKey(row => row.Id);
            entity.Property(row => row.Id).ValueGeneratedNever();
            entity.Property(row => row.Name).HasMaxLength(200).IsRequired();
            entity.HasMany(row => row.Trades).WithOne().HasForeignKey(row => row.PortfolioId).OnDelete(DeleteBehavior.Cascade);
        });
        model.Entity<PortfolioTradeEntity>(entity =>
        {
            entity.HasKey(row => new { row.PortfolioId, row.TradeId });
            entity.HasOne<TradeEntity>().WithMany().HasForeignKey(row => row.TradeId).OnDelete(DeleteBehavior.Cascade);
        });
    }
}

public sealed class HedgingDbContextFactory : IDesignTimeDbContextFactory<HedgingDbContext>
{
    public HedgingDbContext CreateDbContext(string[] args)
    {
        // Scaffolding needs a provider, but never opens a connection or embeds a credential.
        var connection = Environment.GetEnvironmentVariable("ConnectionStrings__Database")
            ?? "Server=localhost;Database=Hedging;Integrated Security=True;TrustServerCertificate=True";
        return new(new DbContextOptionsBuilder<HedgingDbContext>().UseSqlServer(connection).Options);
    }
}
