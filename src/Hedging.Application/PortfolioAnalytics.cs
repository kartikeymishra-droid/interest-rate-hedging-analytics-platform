using Hedging.Domain.Curves;
using Hedging.Domain.Pricing;
using Hedging.Domain.Risk;

namespace Hedging.Application;

/// <summary>A trade's base value in portfolio reporting.</summary>
public sealed record TradeValue(Guid Id, string Name, TradeType Type, double Npv);

/// <summary>Portfolio market context loaded once for consistent pricing and scenario calculations.</summary>
public sealed record PortfolioContext(Portfolio Portfolio, BuiltCurve Market, IReadOnlyList<Trade> Trades);

/// <summary>Aggregate portfolio risk in currency and currency per basis point.</summary>
public sealed record PortfolioRisk(Guid PortfolioId, Guid SnapshotId, double Npv, double Dv01,
    IReadOnlyList<KeyRateSensitivity> KeyRates, IReadOnlyList<TradeValue> Trades);

/// <summary>Dispatches portable trade terms to the corresponding pure domain pricer.</summary>
public static class TradeValuation
{
    /// <summary>Returns contractual-direction swap NPV or purchased cap/floor value.</summary>
    public static double Price(Trade trade, DiscountCurve curve) => trade.Type switch
    {
        TradeType.Swap => new SwapPricer().Price(new(trade.Notional, trade.StartDate, trade.MaturityDate,
            trade.FixedRate, trade.Direction), curve).Npv,
        TradeType.CapFloor => new CapFloorPricer().Price(new(trade.Notional, trade.StartDate, trade.MaturityDate,
            trade.Strike, trade.IsCap), curve, new NormalVolatility(trade.NormalVolatility)).Price,
        _ => throw new ArgumentException("Unsupported trade type.", nameof(trade))
    };
}

/// <summary>Loads market context and computes quote-based aggregate portfolio risk.</summary>
public sealed partial class PortfolioAnalytics(ITradeRepository repository, CurveService curves)
{
    /// <summary>Loads a portfolio and its trades, rejecting missing memberships rather than omitting exposure.</summary>
    public async Task<PortfolioContext> LoadAsync(Guid portfolioId, Guid snapshotId,
        InterpolationMethod interpolation = InterpolationMethod.LogLinearDiscount, CancellationToken cancellationToken = default)
    {
        var portfolio = await repository.GetPortfolioAsync(portfolioId, cancellationToken)
            ?? throw new KeyNotFoundException("Portfolio does not exist.");
        var market = await curves.GetAsync(snapshotId, interpolation, cancellationToken);
        var found = (await repository.GetManyAsync(portfolio.TradeIds, cancellationToken)).ToDictionary(trade => trade.Id);
        if (found.Count != portfolio.TradeIds.Count)
            throw new KeyNotFoundException("Portfolio membership changed during pricing; reload and retry.");
        return new(portfolio, market, portfolio.TradeIds.Select(id => found[id]).ToArray());
    }

    /// <summary>Recalibrates each bumped curve once and prices the full portfolio on it.</summary>
    public async Task<PortfolioRisk> RiskAsync(Guid portfolioId, Guid snapshotId,
        InterpolationMethod interpolation = InterpolationMethod.LogLinearDiscount, CancellationToken cancellationToken = default)
    {
        var context = await LoadAsync(portfolioId, snapshotId, interpolation, cancellationToken);
        var risk = new RateRiskCalculator().Calculate(context.Market.Curve, context.Market.Snapshot.Inputs,
            curve => context.Trades.Sum(trade => TradeValuation.Price(trade, curve)));
        return new(portfolioId, snapshotId, risk.Npv, risk.Dv01, risk.KeyRates,
            context.Trades.Select(trade => new TradeValue(trade.Id, trade.Name, trade.Type, TradeValuation.Price(trade, context.Market.Curve))).ToArray());
    }
}
