using Hedging.Domain.Curves;
using Hedging.Domain.Pricing;
using Hedging.Domain.Risk;

namespace Hedging.Application;

/// <summary>A par-swap hedge recommendation with nonnegative notional and explicit direction.</summary>
public sealed record HedgeTrade(int TenorMonths, double Notional, SwapDirection Direction, double ParRate);
/// <summary>Hedge recommendations and remaining bucket exposure, without executing any trades.</summary>
public sealed record PortfolioHedge(IReadOnlyList<HedgeTrade> Hedges, IReadOnlyList<KeyRateSensitivity> ResidualRisk,
    double InitialNorm, double ResidualNorm);
/// <summary>Scenario valuation for one trade; P&amp;L is shocked minus base value.</summary>
public sealed record ScenarioTrade(Guid Id, string Name, double BaseNpv, double ShockedNpv, double Pnl);
/// <summary>A deterministic portfolio scenario with a trade-level P&amp;L breakdown.</summary>
public sealed record PortfolioScenario(Guid PortfolioId, ScenarioKind Kind, double BaseNpv, double ShockedNpv,
    double Pnl, IReadOnlyList<ScenarioTrade> Trades);

public sealed partial class PortfolioAnalytics
{
    private const double HedgeUnitNotional = 1_000_000;

    /// <summary>Fits selected par-swap quote-risk columns by least squares and reports the unhedged residual.</summary>
    public async Task<PortfolioHedge> HedgeAsync(Guid portfolioId, Guid snapshotId, IReadOnlyList<int> tenorMonths,
        InterpolationMethod interpolation = InterpolationMethod.LogLinearDiscount, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(tenorMonths);
        if (tenorMonths.Count == 0 || tenorMonths.Distinct().Count() != tenorMonths.Count || tenorMonths.Any(tenor => tenor < 1))
            throw new ArgumentException("Choose at least one distinct positive hedge tenor.", nameof(tenorMonths));
        var context = await LoadAsync(portfolioId, snapshotId, interpolation, cancellationToken);
        if (tenorMonths.Any(tenor => tenor > context.Market.Snapshot.Inputs[^1].TenorMonths))
            throw new ArgumentException("Hedge tenor exceeds the calibrated curve horizon.", nameof(tenorMonths));
        var curve = context.Market.Curve;
        var inputs = context.Market.Snapshot.Inputs;
        var riskCalculator = new RateRiskCalculator();
        var portfolioRisk = riskCalculator.Calculate(curve, inputs, bumped => context.Trades.Sum(trade => TradeValuation.Price(trade, bumped)));
        var matrix = new double[inputs.Count, tenorMonths.Count];
        var parRates = new double[tenorMonths.Count];
        var pricer = new SwapPricer();
        for (var column = 0; column < tenorMonths.Count; column++)
        {
            var swap = new InterestRateSwap(HedgeUnitNotional, curve.ValuationDate,
                curve.ValuationDate.AddMonths(tenorMonths[column]), 0, SwapDirection.PayFixed);
            parRates[column] = pricer.Price(swap, curve).ParRate;
            swap = swap with { FixedRate = parRates[column] };
            var hedgeRisk = riskCalculator.Calculate(curve, inputs, bumped => pricer.Price(swap, bumped).Npv);
            for (var row = 0; row < inputs.Count; row++) matrix[row, column] = hedgeRisk.KeyRates[row].Dv01;
        }
        var solution = HedgeOptimizer.Solve(portfolioRisk.KeyRates.Select(bucket => bucket.Dv01).ToArray(), matrix);
        var hedges = tenorMonths.Select((tenor, index) => new HedgeTrade(tenor,
            Math.Abs(solution.Weights[index]) * HedgeUnitNotional,
            solution.Weights[index] >= 0 ? SwapDirection.PayFixed : SwapDirection.ReceiveFixed, parRates[index])).ToArray();
        var residual = portfolioRisk.KeyRates.Select((bucket, index) => bucket with { Dv01 = solution.ResidualRisk[index] }).ToArray();
        return new(hedges, residual, solution.InitialNorm, solution.ResidualNorm);
    }

    /// <summary>Rebuilds the shocked curve once, preserving trade terms and normal volatilities.</summary>
    public async Task<PortfolioScenario> ScenarioAsync(Guid portfolioId, Guid snapshotId, CurveShock shock,
        InterpolationMethod interpolation = InterpolationMethod.LogLinearDiscount, CancellationToken cancellationToken = default)
    {
        var context = await LoadAsync(portfolioId, snapshotId, interpolation, cancellationToken);
        var shocked = ScenarioEngine.Apply(context.Market.Curve, context.Market.Snapshot.Inputs, shock);
        var trades = context.Trades.Select(trade =>
        {
            var baseline = TradeValuation.Price(trade, context.Market.Curve);
            var value = TradeValuation.Price(trade, shocked);
            return new ScenarioTrade(trade.Id, trade.Name, baseline, value, value - baseline);
        }).ToArray();
        return new(portfolioId, shock.Kind, trades.Sum(trade => trade.BaseNpv), trades.Sum(trade => trade.ShockedNpv),
            trades.Sum(trade => trade.Pnl), trades);
    }
}
