using Hedging.Application;
using Hedging.Domain.Curves;
using Hedging.Domain.Pricing;
using Microsoft.EntityFrameworkCore;

namespace Hedging.Infrastructure;

public sealed class SeedMarketDataProvider : IMarketDataProvider
{
    public static readonly Guid SnapshotId = Guid.Parse("10000000-0000-0000-0000-000000000001");
    public static readonly Guid PortfolioId = Guid.Parse("20000000-0000-0000-0000-000000000001");

    public Task<MarketDataSnapshot> GetAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        CurveQuote[] quotes =
        [
            new(CurveInstrument.Deposit, 1, .0432), new(CurveInstrument.ForwardRate, 3, .0428, 1),
            new(CurveInstrument.OisSwap, 6, .0423), new(CurveInstrument.OisSwap, 12, .0415),
            new(CurveInstrument.OisSwap, 24, .0401), new(CurveInstrument.OisSwap, 36, .0395),
            new(CurveInstrument.OisSwap, 60, .0392), new(CurveInstrument.OisSwap, 84, .0395),
            new(CurveInstrument.OisSwap, 120, .0402), new(CurveInstrument.OisSwap, 180, .0410),
            new(CurveInstrument.OisSwap, 240, .0413), new(CurveInstrument.OisSwap, 360, .0407)
        ];
        return Task.FromResult(new MarketDataSnapshot(SnapshotId, "Illustrative USD SOFR · 2025-01-02", new(2025, 1, 2), 1, Array.AsReadOnly(quotes)));
    }
}

public static class SeedData
{
    public static async Task InitializeAsync(HedgingDbContext database, IMarketDataProvider provider, CancellationToken cancellationToken = default)
    {
        await database.Database.MigrateAsync(cancellationToken);
        var snapshot = await provider.GetAsync(cancellationToken);
        if (!await database.MarketDataSnapshots.AnyAsync(row => row.Id == snapshot.Id, cancellationToken))
            await new CurveRepository(database).SaveAsync(snapshot, null, cancellationToken);
        if (await database.Portfolios.AnyAsync(row => row.Id == SeedMarketDataProvider.PortfolioId, cancellationToken)) return;

        var portfolio = new PortfolioEntity { Id = SeedMarketDataProvider.PortfolioId, Name = "USD rates demonstration" };
        database.Portfolios.Add(portfolio);
        int[] maturities = [2, 3, 5, 7, 10, 15, 5, 7, 3, 10];
        for (var index = 0; index < maturities.Length; index++)
        {
            var type = index < 6 ? TradeType.Swap : TradeType.CapFloor;
            var isCap = index % 2 == 0;
            var direction = index % 2 == 0 ? SwapDirection.PayFixed : SwapDirection.ReceiveFixed;
            var name = type == TradeType.Swap ? $"SOFR {direction} {maturities[index]}Y" : $"SOFR {(isCap ? "cap" : "floor")} {maturities[index]}Y";
            var trade = new Trade(Guid.Parse($"30000000-0000-0000-0000-{index + 1:D12}"), name, type,
                5_000_000 + index * 1_000_000, snapshot.ValuationDate.AddMonths(3), snapshot.ValuationDate.AddYears(maturities[index]),
                .039 + index * .0002, .04, direction, isCap, .01);
            database.Trades.Add(TradeRepository.ToEntity(trade));
            portfolio.Trades.Add(new() { PortfolioId = portfolio.Id, TradeId = trade.Id });
        }
        await database.SaveChangesAsync(cancellationToken);
    }
}
