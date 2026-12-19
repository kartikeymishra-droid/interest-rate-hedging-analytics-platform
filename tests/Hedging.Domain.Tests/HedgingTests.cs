using Hedging.Domain.Curves;
using Hedging.Domain.Risk;

namespace Hedging.Domain.Tests;

public class HedgingTests
{
    [Fact]
    public void LeastSquaresNeutralizesHedgeableBucketsAndReportsResidual()
    {
        var result = HedgeOptimizer.Solve([100, 50, 10], new double[,] { { -10, 0 }, { 0, -10 }, { 0, 0 } });
        Assert.Equal(10, result.Weights[0], 10);
        Assert.Equal(5, result.Weights[1], 10);
        Assert.Equal(0, result.ResidualRisk[0], 10);
        Assert.Equal(0, result.ResidualRisk[1], 10);
        Assert.Equal(10, result.ResidualRisk[2], 10);
        Assert.True(result.ResidualNorm < result.InitialNorm);
    }

    [Fact]
    public void ColumnPivotingPreservesOriginalHedgeOrder()
    {
        var result = HedgeOptimizer.Solve([3, 200], new double[,] { { 1, 0 }, { 0, 100 } });
        Assert.Equal(-3, result.Weights[0], 10);
        Assert.Equal(-2, result.Weights[1], 10);
        Assert.True(result.ResidualNorm < 1e-10);
    }

    [Fact]
    public void DependentHedgesAreRejected()
    {
        Assert.Throws<ArgumentException>(() => HedgeOptimizer.Solve([10, 20], new double[,] { { 1, 2 }, { 2, 4 } }));
        Assert.Throws<ArgumentException>(() => HedgeOptimizer.Solve([double.NaN], new double[,] { { 1 } }));
    }

    [Fact]
    public void ZeroShockPreservesCurveAndSteepenerRotatesQuotes()
    {
        var asOf = new DateOnly(2025, 1, 2);
        CurveQuote[] quotes = [new(CurveInstrument.Deposit, 1, .04), new(CurveInstrument.OisSwap, 12, .04), new(CurveInstrument.OisSwap, 60, .04)];
        var curve = new CurveBootstrapper().Build(asOf, quotes);
        var zero = ScenarioEngine.Apply(curve, quotes, new(ScenarioKind.Parallel, 0));
        for (var index = 0; index < curve.Pillars.Count; index++)
            Assert.Equal(curve.Pillars[index].DiscountFactor, zero.Pillars[index].DiscountFactor, 12);
        var steepened = ScenarioEngine.Apply(curve, quotes, new(ScenarioKind.Steepener, 10));
        var bootstrapper = new CurveBootstrapper();
        Assert.Equal(.039, bootstrapper.ImpliedQuote(steepened, quotes[0]), 10);
        Assert.Equal(.041, bootstrapper.ImpliedQuote(steepened, quotes[^1]), 10);
        Assert.Throws<ArgumentException>(() => ScenarioEngine.Apply(curve, quotes, new(ScenarioKind.Custom, 0, [1, 2])));
    }
}
