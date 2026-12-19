namespace Hedging.Domain.Dates;

/// <summary>An adjusted accrual interval with payment at its end, with no payment lag.</summary>
public sealed record AccrualPeriod(DateOnly StartDate, DateOnly EndDate, DateOnly PaymentDate, double AccrualFactor);

/// <summary>Forward-generated schedules with modified-following adjustment and a short final stub.</summary>
public static class Schedule
{
    /// <summary>Anchors dates to the original effective date, preserving end-of-month where applicable.</summary>
    public static IReadOnlyList<AccrualPeriod> Generate(DateOnly start, DateOnly maturity, int frequencyMonths,
        DayCountConvention dayCount, bool preserveEndOfMonth = true)
    {
        if (maturity <= start) throw new ArgumentException("Maturity must follow the effective date.", nameof(maturity));
        if (frequencyMonths is < 1 or > 12) throw new ArgumentOutOfRangeException(nameof(frequencyMonths), "Frequency must be between 1 and 12 months.");
        if (!Enum.IsDefined(dayCount)) throw new ArgumentOutOfRangeException(nameof(dayCount));

        var endOfMonth = preserveEndOfMonth && start.Day == DateTime.DaysInMonth(start.Year, start.Month);
        var periods = new List<AccrualPeriod>();
        var previous = UsHolidayCalendar.ModifiedFollowing(start);
        var totalMonths = (maturity.Year - start.Year) * 12 + maturity.Month - start.Month;
        for (var months = frequencyMonths; ; months += frequencyMonths)
        {
            // Clamp before AddMonths so schedules near DateOnly.MaxValue remain representable.
            var next = maturity;
            if (months <= totalMonths)
            {
                next = start.AddMonths(months);
                if (endOfMonth) next = new(next.Year, next.Month, DateTime.DaysInMonth(next.Year, next.Month));
                if (next > maturity) next = maturity;
            }

            var adjusted = UsHolidayCalendar.ModifiedFollowing(next);
            if (adjusted <= previous) throw new ArgumentException("Business-day adjustment collapses an accrual period.");
            periods.Add(new(previous, adjusted, adjusted, DayCount.YearFraction(previous, adjusted, dayCount)));
            if (next == maturity) return periods.AsReadOnly();
            previous = adjusted;
        }
    }
}
