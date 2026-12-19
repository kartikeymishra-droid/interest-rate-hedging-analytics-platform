using Hedging.Domain.Curves;
using Hedging.Domain.Dates;

namespace Hedging.Domain.Pricing;

/// <summary>The fixed-leg cashflow direction from the trade holder's perspective.</summary>
public enum SwapDirection
{
    /// <summary>Pay fixed and receive compounded overnight interest.</summary>
    PayFixed,
    /// <summary>Receive fixed and pay compounded overnight interest.</summary>
    ReceiveFixed
}

/// <summary>A fixed versus compounded-SOFR swap, with zero spread, no notional exchange, and no payment lag.</summary>
public sealed record InterestRateSwap(double Notional, DateOnly StartDate, DateOnly MaturityDate,
    double FixedRate, SwapDirection Direction, int FixedFrequencyMonths = 12,
    int FloatingFrequencyMonths = 3, DayCountConvention FixedDayCount = DayCountConvention.Actual360);

/// <summary>Unsigned leg PVs, contractual-direction NPV, and the fair fixed rate.</summary>
public sealed record SwapPrice(double Npv, double ParRate, double FixedLegPv, double FloatingLegPv);

/// <summary>Single-curve discounting and projection of fixed and compounded overnight swap cashflows.</summary>
public sealed class SwapPricer
{
    /// <summary>Prices unseasoned swaps; future compounded accruals use DF(start)/DF(end) - 1.</summary>
    public SwapPrice Price(InterestRateSwap swap, DiscountCurve curve)
    {
        ArgumentNullException.ThrowIfNull(swap);
        ArgumentNullException.ThrowIfNull(curve);
        if (!double.IsFinite(swap.Notional) || swap.Notional <= 0 || !double.IsFinite(swap.FixedRate)
            || !Enum.IsDefined(swap.Direction) || swap.StartDate < curve.ValuationDate)
            throw new ArgumentException("Swap requires positive finite notional, a finite rate, a valid direction, and no historical accruals.", nameof(swap));
        var fixedSchedule = Schedule.Generate(swap.StartDate, swap.MaturityDate, swap.FixedFrequencyMonths, swap.FixedDayCount);
        var floatingSchedule = Schedule.Generate(swap.StartDate, swap.MaturityDate, swap.FloatingFrequencyMonths, DayCountConvention.Actual360);
        var annuity = fixedSchedule.Sum(period => period.AccrualFactor * curve.DiscountFactor(period.PaymentDate));
        var floatingUnitPv = floatingSchedule.Sum(period =>
            (curve.DiscountFactor(period.StartDate) / curve.DiscountFactor(period.EndDate) - 1)
            * curve.DiscountFactor(period.PaymentDate));
        var fixedPv = swap.Notional * swap.FixedRate * annuity;
        var floatingPv = swap.Notional * floatingUnitPv;
        var direction = swap.Direction == SwapDirection.ReceiveFixed ? 1 : -1;
        var npv = direction * (fixedPv - floatingPv);
        if (!double.IsFinite(npv) || !double.IsFinite(fixedPv) || !double.IsFinite(floatingPv))
            throw new ArgumentException("Swap terms produce non-finite cashflow values.", nameof(swap));
        return new(npv, floatingUnitPv / annuity, fixedPv, floatingPv);
    }
}
