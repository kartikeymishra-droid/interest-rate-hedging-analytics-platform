using Hedging.Domain.Curves;
using Hedging.Domain.Pricing;
using Hedging.Domain.Risk;

namespace Hedging.Domain.Tests;

public class SwapTests
{
    private static readonly DateOnly AsOf = new(2025, 1, 2);
    private static readonly CurveQuote[] Quotes =
    [new(CurveInstrument.Deposit, 1, .043), new(CurveInstrument.OisSwap, 12, .042),
     new(CurveInstrument.OisSwap, 24, .041), new(CurveInstrument.OisSwap, 60, .040),
     new(CurveInstrument.OisSwap, 120, .041), new(CurveInstrument.OisSwap, 360, .042)];
    private static readonly InterestRateSwap Receiver = new(10_000_000, AsOf, AsOf.AddYears(5), .04, SwapDirection.ReceiveFixed);

    [Fact]
    public void CashflowTraceReconcilesToLegValues()
    {
        var curve = new CurveBootstrapper().Build(AsOf, Quotes);
        var price = new SwapPricer().Price(Receiver, curve);
        Assert.NotEmpty(price.Cashflows);
        foreach (var flow in price.Cashflows)
        {
            Assert.Equal(Receiver.Notional * flow.Rate * flow.AccrualFactor, flow.Amount, 8);
            Assert.Equal(flow.Amount * flow.DiscountFactor, flow.PresentValue, 8);
        }
        Assert.Equal(price.FixedLegPv, price.Cashflows.Where(flow => flow.Leg == "fixed").Sum(flow => flow.PresentValue), 8);
        Assert.Equal(price.FloatingLegPv, price.Cashflows.Where(flow => flow.Leg == "floating").Sum(flow => flow.PresentValue), 8);
        Assert.Equal(price.Npv, price.FixedLegPv - price.FloatingLegPv, 8);
    }
    [Fact]
    public void ParSwapHasZeroNpv()
    {
        var curve = new CurveBootstrapper().Build(AsOf, Quotes);
        var pricer = new SwapPricer();
        var initial = pricer.Price(Receiver, curve);
        var par = pricer.Price(Receiver with { FixedRate = initial.ParRate }, curve);
        Assert.True(Math.Abs(par.Npv) < 1e-7);
        Assert.Equal(par.FixedLegPv, par.FloatingLegPv, 7);
    }

    [Fact]
    public void PayerAndReceiverHaveOppositeNpvAndRisk()
    {
        var curve = new CurveBootstrapper().Build(AsOf, Quotes);
        var pricer = new SwapPricer();
        var calculator = new RateRiskCalculator();
        var receiver = calculator.Calculate(curve, Quotes, bumped => pricer.Price(Receiver, bumped).Npv);
        var payer = calculator.Calculate(curve, Quotes,
            bumped => pricer.Price(Receiver with { Direction = SwapDirection.PayFixed }, bumped).Npv);
        Assert.True(receiver.Dv01 > 0);
        Assert.True(payer.Dv01 < 0);
        Assert.Equal(-receiver.Npv, payer.Npv, 8);
        Assert.Equal(-receiver.Dv01, payer.Dv01, 8);
        Assert.True(Math.Abs(receiver.KeyRates.Sum(bucket => bucket.Dv01) - receiver.Dv01) < .05);
    }

    [Fact]
    public void CompoundedFloatingLegTelescopesForForwardStartingSwap()
    {
        var curve = new CurveBootstrapper().Build(AsOf, Quotes);
        var swap = Receiver with { StartDate = AsOf.AddMonths(3), MaturityDate = AsOf.AddMonths(63) };
        var price = new SwapPricer().Price(swap, curve);
        Assert.Equal(swap.Notional * (curve.DiscountFactor(swap.StartDate) - curve.DiscountFactor(swap.MaturityDate)),
            price.FloatingLegPv, 7);
    }

    [Fact]
    public void NotionalScalesLegValuesAndNpv()
    {
        var curve = new CurveBootstrapper().Build(AsOf, Quotes);
        var pricer = new SwapPricer();
        var first = pricer.Price(Receiver, curve);
        var second = pricer.Price(Receiver with { Notional = Receiver.Notional * 2 }, curve);
        Assert.Equal(first.Npv * 2, second.Npv, 8);
        Assert.Equal(first.ParRate, second.ParRate);
    }

    [Fact]
    public void SeasonedSwapsAndInvalidTermsAreRejected()
    {
        var curve = new CurveBootstrapper().Build(AsOf, Quotes);
        var pricer = new SwapPricer();
        Assert.Throws<ArgumentException>(() => pricer.Price(Receiver with { StartDate = AsOf.AddDays(-1) }, curve));
        Assert.Throws<ArgumentException>(() => pricer.Price(Receiver with { Notional = 0 }, curve));
        Assert.Throws<ArgumentException>(() => pricer.Price(Receiver with { FixedRate = double.NaN }, curve));
        Assert.Throws<ArgumentException>(() => pricer.Price(Receiver with { Direction = (SwapDirection)99 }, curve));
    }
}
