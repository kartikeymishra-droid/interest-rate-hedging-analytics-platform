using Hedging.Domain.Curves;
using Hedging.Domain.Dates;

namespace Hedging.Domain.Tests;

public class CurveTests
{
    private static readonly DateOnly ValuationDate = new(2025, 1, 2);
    private static readonly CurveQuote[] Quotes =
    [
        new(CurveInstrument.Deposit, 1, .0432),
        new(CurveInstrument.ForwardRate, 3, .0428, 1),
        new(CurveInstrument.OisSwap, 6, .0423),
        new(CurveInstrument.OisSwap, 12, .0415),
        new(CurveInstrument.OisSwap, 24, .0401),
        new(CurveInstrument.OisSwap, 36, .0395),
        new(CurveInstrument.OisSwap, 60, .0392),
        new(CurveInstrument.OisSwap, 84, .0395),
        new(CurveInstrument.OisSwap, 120, .0402),
        new(CurveInstrument.OisSwap, 180, .0410),
        new(CurveInstrument.OisSwap, 240, .0413),
        new(CurveInstrument.OisSwap, 360, .0407)
    ];

    [Theory]
    [InlineData(InterpolationMethod.LogLinearDiscount)]
    [InlineData(InterpolationMethod.LinearZero)]
    public void EveryInstrumentRepricesToItsInputQuote(InterpolationMethod method)
    {
        var bootstrapper = new CurveBootstrapper();
        var curve = bootstrapper.Build(ValuationDate, Quotes, method);
        foreach (var quote in Quotes)
            Assert.True(Math.Abs(bootstrapper.ImpliedQuote(curve, quote) - quote.Rate) < 1e-8);
        Assert.Equal(1, curve.DiscountFactor(ValuationDate));
        var previousDiscount = 1.0;
        foreach (var pillar in curve.Pillars)
        {
            Assert.True(pillar.DiscountFactor > 0);
            Assert.True(pillar.DiscountFactor < previousDiscount);
            previousDiscount = pillar.DiscountFactor;
        }
    }

    [Fact]
    public void LogLinearDiscountInterpolationMatchesGeometricMean()
    {
        var curve = new DiscountCurve(ValuationDate,
            [new(ValuationDate.AddDays(100), .98), new(ValuationDate.AddDays(200), .95)]);
        Assert.Equal(Math.Sqrt(.98 * .95), curve.DiscountFactor(ValuationDate.AddDays(150)), 13);
        Assert.Equal(Math.Sqrt(.98), curve.DiscountFactor(ValuationDate.AddDays(50)), 13);
    }

    [Fact]
    public void LinearZeroInterpolationUsesContinuousAct365Rates()
    {
        var curve = new DiscountCurve(ValuationDate,
            [new(ValuationDate.AddDays(365), Math.Exp(-.04)), new(ValuationDate.AddDays(730), Math.Exp(-.10))],
            InterpolationMethod.LinearZero);
        Assert.Equal(.045, curve.ZeroRate(ValuationDate.AddDays(547)), 4);
        Assert.Equal(.04, curve.ZeroRate(ValuationDate.AddDays(100)), 13);
    }

    [Fact]
    public void ForwardRateUsesDiscountRatioAndActual360()
    {
        var curve = new CurveBootstrapper().Build(ValuationDate, Quotes);
        var start = ValuationDate.AddMonths(2);
        var end = ValuationDate.AddMonths(5);
        var accrual = DayCount.YearFraction(start, end, DayCountConvention.Actual360);
        Assert.Equal((curve.DiscountFactor(start) / curve.DiscountFactor(end) - 1) / accrual, curve.ForwardRate(start, end), 13);
    }

    [Fact]
    public void InvalidPillarsAndExtrapolationAreRejected()
    {
        Assert.Throws<ArgumentException>(() => new DiscountCurve(ValuationDate, []));
        Assert.Throws<ArgumentException>(() => new DiscountCurve(ValuationDate, [new(ValuationDate.AddDays(1), 0)]));
        Assert.Throws<ArgumentException>(() => new DiscountCurve(ValuationDate, [new(ValuationDate.AddDays(1), double.NaN)]));
        Assert.Throws<ArgumentException>(() => new DiscountCurve(ValuationDate,
            [new(ValuationDate.AddDays(2), .99), new(ValuationDate.AddDays(1), .98)]));
        var curve = new CurveBootstrapper().Build(ValuationDate, Quotes);
        Assert.Throws<ArgumentOutOfRangeException>(() => curve.DiscountFactor(ValuationDate.AddDays(-1)));
        Assert.Throws<ArgumentOutOfRangeException>(() => curve.DiscountFactor(ValuationDate.AddYears(31)));
    }

    [Fact]
    public void DuplicateMaturitiesAndInvalidQuotesAreRejected()
    {
        var bootstrapper = new CurveBootstrapper();
        Assert.Throws<ArgumentException>(() => bootstrapper.Build(ValuationDate, [Quotes[0], Quotes[0]]));
        Assert.Throws<ArgumentException>(() => bootstrapper.Build(ValuationDate, [new(CurveInstrument.Deposit, 1, double.NaN)]));
        Assert.Throws<ArgumentException>(() => bootstrapper.Build(ValuationDate, [new(CurveInstrument.ForwardRate, 3, .04, 3)]));
    }

    [Fact]
    public void NegativeRatesCanProduceDiscountFactorsAboveOne()
    {
        var curve = new CurveBootstrapper().Build(ValuationDate, [new(CurveInstrument.Deposit, 1, -.005)]);
        Assert.True(curve.Pillars[0].DiscountFactor > 1);
    }
}
