using Hedging.Domain.Curves;
using Hedging.Domain.Dates;
using Hedging.Domain.Pricing;
using Hedging.Domain.Risk;

namespace Hedging.Domain.Tests;

public class CapFloorTests
{
    private static readonly DateOnly AsOf = new(2025, 1, 2);
    private static readonly CurveQuote[] Quotes =
    [new(CurveInstrument.Deposit, 1, .043), new(CurveInstrument.OisSwap, 12, .042),
     new(CurveInstrument.OisSwap, 60, .04), new(CurveInstrument.OisSwap, 120, .041)];

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void OptionletTraceReconcilesAndUsesTheActualModelInputs(bool isCap)
    {
        var curve = new CurveBootstrapper().Build(AsOf, Quotes);
        var trade = new CapFloor(1_000_000, AsOf.AddMonths(3), AsOf.AddYears(5), .04, isCap);
        var result = new CapFloorPricer().Price(trade, curve, new NormalVolatility(.01));
        Assert.NotEmpty(result.Optionlets);
        Assert.Equal(result.Price, result.Optionlets.Sum(optionlet => optionlet.Price), 8);
        Assert.Equal(result.Vega, result.Optionlets.Sum(optionlet => optionlet.Vega), 8);
        foreach (var optionlet in result.Optionlets)
        {
            var reference = Bachelier.Price(optionlet.ForwardRate, optionlet.Strike,
                optionlet.NormalVolatility, optionlet.ExpiryYears, trade.Notional,
                optionlet.AccrualFactor, optionlet.DiscountFactor, isCap);
            Assert.Equal(reference.Price, optionlet.Price, 8);
            Assert.Equal(curve.DiscountFactor(optionlet.PaymentDate), optionlet.DiscountFactor);
        }
    }
    [Fact]
    public void CapletMatchesIndependentStandardNormalReferenceAtDOne()
    {
        var result = Bachelier.Price(.05, .04, .01, 1, 1_000_000, .25, .95, true);
        var expected = 1_000_000 * .25 * .95 * .01 * (.8413447460685429 + .24197072451914337);
        Assert.Equal(expected, result.Price, 7);
        Assert.Equal(1_000_000 * .25 * .95 * .24197072451914337 * .0001, result.Vega, 10);
    }

    [Fact]
    public void AtTheMoneyCapletHasClosedFormValue()
    {
        var result = Bachelier.Price(.04, .04, .01, 2, 1_000_000, .25, .95, true);
        Assert.Equal(2375 / Math.Sqrt(Math.PI), result.Price, 8);
    }

    [Theory]
    [InlineData(-.02)]
    [InlineData(0)]
    [InlineData(.04)]
    [InlineData(.2)]
    public void OptionletParityHoldsForNegativeAndPositiveForwards(double forward)
    {
        var cap = Bachelier.Price(forward, .03, .01, 2, 1_000_000, .25, .95, true);
        var floor = Bachelier.Price(forward, .03, .01, 2, 1_000_000, .25, .95, false);
        Assert.Equal(1_000_000 * .25 * .95 * (forward - .03), cap.Price - floor.Price, 7);
        Assert.True(cap.Price >= 0 && floor.Price >= 0);
    }

    [Fact]
    public void ZeroVolatilityAndImmediateExpiryUseIntrinsicValue()
    {
        Assert.Equal(2375, Bachelier.Price(.05, .04, 0, 2, 1_000_000, .25, .95, true).Price, 8);
        Assert.Equal(0, Bachelier.Price(.05, .04, .01, 0, 1_000_000, .25, .95, false).Price);
        Assert.Equal(0, Bachelier.Price(.05, .04, .01, 0, 1_000_000, .25, .95, true).Vega);
    }

    [Fact]
    public void CapMinusFloorEqualsForwardSwapCashflows()
    {
        var curve = new CurveBootstrapper().Build(AsOf, Quotes);
        var cap = new CapFloor(1_000_000, AsOf.AddMonths(3), AsOf.AddYears(5), .04, true);
        var pricer = new CapFloorPricer();
        var vol = new NormalVolatility(.01);
        var capValue = pricer.Price(cap, curve, vol);
        var floorValue = pricer.Price(cap with { IsCap = false }, curve, vol);
        var expected = Schedule.Generate(cap.StartDate, cap.MaturityDate, 3, DayCountConvention.Actual360)
            .Sum(period => cap.Notional * period.AccrualFactor * curve.DiscountFactor(period.PaymentDate)
                * (curve.ForwardRate(period.StartDate, period.EndDate) - cap.Strike));
        Assert.Equal(expected, capValue.Price - floorValue.Price, 7);
        const double bump = .000001;
        var up = pricer.Price(cap, curve, new NormalVolatility(.01 + bump));
        var down = pricer.Price(cap, curve, new NormalVolatility(.01 - bump));
        Assert.True(Math.Abs(capValue.Vega - (up.Price - down.Price) / (2 * bump) * .0001) < 1e-6);
        var risk = new RateRiskCalculator().Calculate(curve, Quotes, bumped => pricer.Price(cap, bumped, vol).Price);
        Assert.True(double.IsFinite(risk.Dv01));
    }

    [Fact]
    public void VolatilityCurveInterpolatesAndUsesFlatTails()
    {
        var vol = new NormalVolatility([new(1, .01), new(3, .014)]);
        Assert.Equal(.01, vol.At(0));
        Assert.Equal(.012, vol.At(2), 12);
        Assert.Equal(.014, vol.At(5));
        Assert.Throws<ArgumentException>(() => new NormalVolatility(-.01));
        Assert.Throws<ArgumentException>(() => new NormalVolatility([new(2, .01), new(1, .01)]));
        Assert.Throws<ArgumentException>(() => Bachelier.Price(.04, .04, double.NaN, 1, 1, 1, 1, true));
    }
}
