using Hedging.Domain.Dates;

namespace Hedging.Domain.Curves;

/// <summary>Interpolation in log-discount space or continuously compounded zero-rate space.</summary>
public enum InterpolationMethod
{
    /// <summary>Log-linear discount factors give piecewise constant instantaneous forward rates.</summary>
    LogLinearDiscount,
    /// <summary>Linear continuously compounded ACT/365F zero rates.</summary>
    LinearZero
}

/// <summary>A dated positive discount factor relative to the curve valuation date.</summary>
public sealed record CurvePillar(DateOnly Date, double DiscountFactor);

/// <summary>Immutable single-curve SOFR discounting and projection with no extrapolation.</summary>
public sealed class DiscountCurve
{
    private readonly double[] times;
    private readonly double[] logDiscounts;

    /// <summary>Constructs a curve from strictly increasing future dates and finite positive discounts.</summary>
    public DiscountCurve(DateOnly valuationDate, IEnumerable<CurvePillar> pillars,
        InterpolationMethod interpolation = InterpolationMethod.LogLinearDiscount)
    {
        ArgumentNullException.ThrowIfNull(pillars);
        if (!Enum.IsDefined(interpolation)) throw new ArgumentOutOfRangeException(nameof(interpolation));
        var points = pillars.ToArray();
        if (points.Length == 0) throw new ArgumentException("A curve needs at least one pillar.", nameof(pillars));
        var previous = valuationDate;
        foreach (var point in points)
        {
            if (point is null || point.Date <= previous || !double.IsFinite(point.DiscountFactor) || point.DiscountFactor <= 0)
                throw new ArgumentException("Pillars must have increasing future dates and finite positive discounts.", nameof(pillars));
            previous = point.Date;
        }
        ValuationDate = valuationDate;
        Interpolation = interpolation;
        Pillars = Array.AsReadOnly(points);
        times = points.Select(point => Time(point.Date)).ToArray();
        logDiscounts = points.Select(point => Math.Log(point.DiscountFactor)).ToArray();
    }

    /// <summary>The date on which discount factors equal one.</summary>
    public DateOnly ValuationDate { get; }
    /// <summary>The selected interpolation convention.</summary>
    public InterpolationMethod Interpolation { get; }
    /// <summary>Read-only calibrated discount factors in maturity order.</summary>
    public IReadOnlyList<CurvePillar> Pillars { get; }

    /// <summary>Returns an interpolated discount factor, with DF(valuation date) = 1.</summary>
    public double DiscountFactor(DateOnly date)
    {
        if (date < ValuationDate || date > Pillars[^1].Date)
            throw new ArgumentOutOfRangeException(nameof(date), "Date is outside the calibrated curve horizon.");
        if (date == ValuationDate) return 1;
        var time = Time(date);
        var index = Array.BinarySearch(times, time);
        if (index >= 0) return Pillars[index].DiscountFactor;
        var right = ~index;
        if (right == 0) return Math.Exp(logDiscounts[0] * time / times[0]);
        var left = right - 1;
        var weight = (time - times[left]) / (times[right] - times[left]);
        if (Interpolation == InterpolationMethod.LogLinearDiscount)
            return Math.Exp(logDiscounts[left] + weight * (logDiscounts[right] - logDiscounts[left]));
        var leftZero = -logDiscounts[left] / times[left];
        var rightZero = -logDiscounts[right] / times[right];
        return Math.Exp(-(leftZero + weight * (rightZero - leftZero)) * time);
    }

    /// <summary>Continuously compounded ACT/365F zero rate; the valuation-date limit is the first pillar zero.</summary>
    public double ZeroRate(DateOnly date) => date == ValuationDate
        ? -logDiscounts[0] / times[0]
        : -Math.Log(DiscountFactor(date)) / Time(date);

    /// <summary>Simple ACT/360 forward rate, (DF(start)/DF(end) - 1) / accrual.</summary>
    public double ForwardRate(DateOnly start, DateOnly end)
    {
        if (end <= start) throw new ArgumentException("Forward end must follow start.", nameof(end));
        return (DiscountFactor(start) / DiscountFactor(end) - 1)
            / DayCount.YearFraction(start, end, DayCountConvention.Actual360);
    }

    private double Time(DateOnly date) => (date.DayNumber - ValuationDate.DayNumber) / 365.0;
}
