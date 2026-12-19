using Hedging.Domain.Curves;
using Hedging.Domain.Dates;

namespace Hedging.Domain.Pricing;

/// <summary>A purchased cap or floor on quarterly SOFR-equivalent forward accruals with zero payment lag.</summary>
public sealed record CapFloor(double Notional, DateOnly StartDate, DateOnly MaturityDate,
    double Strike, bool IsCap, int FrequencyMonths = 3);

/// <summary>Decomposes a cap or floor into normal-model optionlets with ACT/360 accruals.</summary>
public sealed class CapFloorPricer
{
    /// <summary>Uses accrual-start option expiries and ACT/365F option time; vega is per parallel 1bp normal-vol increase.</summary>
    public OptionPrice Price(CapFloor trade, DiscountCurve curve, NormalVolatility volatility)
    {
        ArgumentNullException.ThrowIfNull(trade);
        ArgumentNullException.ThrowIfNull(curve);
        ArgumentNullException.ThrowIfNull(volatility);
        if (!double.IsFinite(trade.Notional) || trade.Notional <= 0 || !double.IsFinite(trade.Strike)
            || trade.StartDate < curve.ValuationDate)
            throw new ArgumentException("Cap/floor requires finite positive notional, finite strike, and no historical fixings.", nameof(trade));
        var price = 0.0;
        var vega = 0.0;
        foreach (var period in Schedule.Generate(trade.StartDate, trade.MaturityDate, trade.FrequencyMonths, DayCountConvention.Actual360))
        {
            var expiry = (period.StartDate.DayNumber - curve.ValuationDate.DayNumber) / 365.0;
            var optionlet = Bachelier.Price(curve.ForwardRate(period.StartDate, period.EndDate), trade.Strike,
                volatility.At(expiry), expiry, trade.Notional, period.AccrualFactor,
                curve.DiscountFactor(period.PaymentDate), trade.IsCap);
            price += optionlet.Price;
            vega += optionlet.Vega;
        }
        if (!double.IsFinite(price) || !double.IsFinite(vega)) throw new ArgumentException("Cap/floor terms produce non-finite values.", nameof(trade));
        return new(price, vega);
    }
}
