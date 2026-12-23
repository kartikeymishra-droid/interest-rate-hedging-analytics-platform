using Hedging.Application;
using Hedging.Domain.Curves;
using Microsoft.EntityFrameworkCore;

namespace Hedging.Infrastructure;

public sealed class CurveRepository(HedgingDbContext database) : ICurveRepository
{
    public async Task<MarketDataSnapshot?> GetAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var row = await database.MarketDataSnapshots.AsNoTracking().Include(snapshot => snapshot.Inputs)
            .SingleOrDefaultAsync(snapshot => snapshot.Id == id, cancellationToken);
        return row is null ? null : new(row.Id, row.Name, row.ValuationDate, row.Revision,
            Array.AsReadOnly(row.Inputs.OrderBy(input => input.TenorMonths)
                .Select(input => new CurveQuote(input.Instrument, input.TenorMonths, input.Quote, input.ForwardStartMonths)).ToArray()));
    }

    public async Task SaveAsync(MarketDataSnapshot snapshot, long? expectedRevision, CancellationToken cancellationToken = default)
    {
        var row = await database.MarketDataSnapshots.Include(existing => existing.Inputs)
            .SingleOrDefaultAsync(existing => existing.Id == snapshot.Id, cancellationToken);
        if ((row is null && expectedRevision is not null) || (row is not null && row.Revision != expectedRevision))
            throw new SnapshotConflictException("Snapshot changed while preparing this update; reload and retry.");
        if (row is null)
        {
            row = new() { Id = snapshot.Id };
            database.MarketDataSnapshots.Add(row);
        }
        row.Name = snapshot.Name;
        row.ValuationDate = snapshot.ValuationDate;
        row.Revision = snapshot.Revision;
        var tenors = snapshot.Inputs.Select(input => input.TenorMonths).ToHashSet();
        foreach (var obsolete in row.Inputs.Where(input => !tenors.Contains(input.TenorMonths)).ToArray())
            database.CurveInputs.Remove(obsolete);
        foreach (var quote in snapshot.Inputs)
        {
            var input = row.Inputs.SingleOrDefault(existing => existing.TenorMonths == quote.TenorMonths);
            if (input is null)
            {
                input = new() { SnapshotId = snapshot.Id, TenorMonths = quote.TenorMonths };
                row.Inputs.Add(input);
            }
            input.Instrument = quote.Instrument;
            input.ForwardStartMonths = quote.ForwardStartMonths;
            input.Quote = quote.Rate;
        }
        try { await database.SaveChangesAsync(cancellationToken); }
        catch (DbUpdateConcurrencyException) { throw new SnapshotConflictException("Snapshot revision conflict; reload and retry."); }
        catch (DbUpdateException exception) when (expectedRevision is null && exception.InnerException is Microsoft.Data.SqlClient.SqlException { Number: 2601 or 2627 })
        { throw new SnapshotConflictException("Snapshot identifier already exists; reload and retry."); }
    }
}

public sealed class TradeRepository(HedgingDbContext database) : ITradeRepository
{
    public async Task<IReadOnlyList<Trade>> ListAsync(CancellationToken cancellationToken = default) =>
        (await database.Trades.AsNoTracking().OrderBy(row => row.Name).ThenBy(row => row.Id).ToListAsync(cancellationToken))
        .Select(ToTrade).ToArray();

    public async Task<Trade?> GetAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var row = await database.Trades.AsNoTracking().SingleOrDefaultAsync(row => row.Id == id, cancellationToken);
        return row is null ? null : ToTrade(row);
    }

    public async Task<IReadOnlyList<Trade>> GetManyAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken = default) =>
        (await database.Trades.AsNoTracking().Where(row => ids.Contains(row.Id)).ToListAsync(cancellationToken))
        .Select(ToTrade).ToArray();

    public async Task AddAsync(Trade trade, Guid? portfolioId = null, CancellationToken cancellationToken = default)
    {
        if (portfolioId is not null && !await database.Portfolios.AnyAsync(row => row.Id == portfolioId, cancellationToken))
            throw new KeyNotFoundException("Portfolio does not exist.");
        database.Trades.Add(ToEntity(trade));
        if (portfolioId is not null) database.PortfolioTrades.Add(new() { PortfolioId = portfolioId.Value, TradeId = trade.Id });
        await database.SaveChangesAsync(cancellationToken);
    }

    public async Task UpdateAsync(Trade trade, CancellationToken cancellationToken = default)
    {
        var row = await database.Trades.SingleOrDefaultAsync(row => row.Id == trade.Id, cancellationToken)
            ?? throw new KeyNotFoundException("Trade does not exist.");
        database.Entry(row).CurrentValues.SetValues(ToEntity(trade));
        await database.SaveChangesAsync(cancellationToken);
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var row = await database.Trades.SingleOrDefaultAsync(row => row.Id == id, cancellationToken)
            ?? throw new KeyNotFoundException("Trade does not exist.");
        database.Trades.Remove(row);
        await database.SaveChangesAsync(cancellationToken);
    }

    public async Task<Portfolio?> GetPortfolioAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var row = await database.Portfolios.AsNoTracking().Include(portfolio => portfolio.Trades)
            .SingleOrDefaultAsync(portfolio => portfolio.Id == id, cancellationToken);
        return row is null ? null : new(row.Id, row.Name, Array.AsReadOnly(row.Trades.Select(trade => trade.TradeId).Order().ToArray()));
    }

    internal static Trade ToTrade(TradeEntity row) => new(row.Id, row.Name, row.Type, row.Notional, row.StartDate,
        row.MaturityDate, row.FixedRate, row.Strike, row.Direction, row.IsCap, row.NormalVolatility);

    internal static TradeEntity ToEntity(Trade trade) => new()
    {
        Id = trade.Id, Name = trade.Name, Type = trade.Type, Notional = trade.Notional, StartDate = trade.StartDate,
        MaturityDate = trade.MaturityDate, FixedRate = trade.FixedRate, Strike = trade.Strike, Direction = trade.Direction,
        IsCap = trade.IsCap, NormalVolatility = trade.NormalVolatility
    };
}
