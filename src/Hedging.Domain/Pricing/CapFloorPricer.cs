using Hedging.Domain.Curves;
using Hedging.Domain.Dates;

namespace Hedging.Domain.Pricing;

/// <summary>A purchased cap or floor on quarterly SOFR-equivalent forward accruals with zero payment lag.</summary>
public sealed record CapFloor(double Notional, DateOnly StartDate, DateOnly MaturityDate,
    double Strike, bool IsCap, int FrequencyMonths = 3);

/// <summary>One quarterly optionlet and the exact model inputs used in its valuation.</summary>
public sealed record OptionletValue(DateOnly StartDate, DateOnly EndDate, DateOnly PaymentDate,
    double AccrualFactor, double ExpiryYears, double ForwardRate, double Strike,
    double NormalVolatility, double DiscountFactor, double Price, double Vega);

/// <summary>Purchased option premium, vega per one normal-volatility basis point, and the payment trace.</summary>
public sealed record CapFloorPrice(double Price, double Vega, IReadOnlyList<OptionletValue> Optionlets);
/// <summary>Decomposes a cap or floor into normal-model optionlets with ACT/360 accruals.</summary>
public sealed class CapFloorPricer
{
    /// <summary>Uses accrual-start option expiries and ACT/365F option time; vega is per parallel 1bp normal-vol increase.</summary>
    public CapFloorPrice Price(CapFloor trade, DiscountCurve curve, NormalVolatility volatility)
    {
        ArgumentNullException.ThrowIfNull(trade);
        ArgumentNullException.ThrowIfNull(curve);
        ArgumentNullException.ThrowIfNull(volatility);
        if (!double.IsFinite(trade.Notional) || trade.Notional <= 0 || !double.IsFinite(trade.Strike)
            || trade.StartDate < curve.ValuationDate)
            throw new ArgumentException("Cap/floor requires finite positive notional, finite strike, and no historical fixings.", nameof(trade));
        var optionlets = new List<OptionletValue>();
        var price = 0.0;
        var vega = 0.0;
        foreach (var period in Schedule.Generate(trade.StartDate, trade.MaturityDate, trade.FrequencyMonths, DayCountConvention.Actual360))
        {
            var expiry = (period.StartDate.DayNumber - curve.ValuationDate.DayNumber) / 365.0;
            var forward = curve.ForwardRate(period.StartDate, period.EndDate);
            var normalVol = volatility.At(expiry);
            var discount = curve.DiscountFactor(period.PaymentDate);
            var optionlet = Bachelier.Price(forward, trade.Strike, normalVol, expiry,
                trade.Notional, period.AccrualFactor, discount, trade.IsCap);
            optionlets.Add(new(period.StartDate, period.EndDate, period.PaymentDate, period.AccrualFactor,
                expiry, forward, trade.Strike, normalVol, discount, optionlet.Price, optionlet.Vega));
            price += optionlet.Price;
            vega += optionlet.Vega;
        }
        if (!double.IsFinite(price) || !double.IsFinite(vega)) throw new ArgumentException("Cap/floor terms produce non-finite values.", nameof(trade));
        return new(price, vega, optionlets.AsReadOnly());
    }
}
