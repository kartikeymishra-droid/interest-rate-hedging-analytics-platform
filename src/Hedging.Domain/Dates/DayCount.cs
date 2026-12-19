namespace Hedging.Domain.Dates;

/// <summary>Supported money-market and US bond-basis accrual conventions.</summary>
public enum DayCountConvention
{
    /// <summary>Actual elapsed days divided by 360.</summary>
    Actual360,
    /// <summary>US 30/360 with end-of-February adjustments.</summary>
    Thirty360Us
}

/// <summary>Accrual fractions for ACT/360 and US 30/360.</summary>
public static class DayCount
{
    /// <summary>Returns elapsed convention days divided by 360; reversed dates are invalid.</summary>
    public static double YearFraction(DateOnly start, DateOnly end, DayCountConvention convention)
    {
        if (end < start) throw new ArgumentException("Accrual end must be on or after start.", nameof(end));
        if (!Enum.IsDefined(convention)) throw new ArgumentOutOfRangeException(nameof(convention));
        if (convention == DayCountConvention.Actual360) return (end.DayNumber - start.DayNumber) / 360.0;

        var firstDay = start.Day;
        var lastDay = end.Day;
        var startIsFebruaryEnd = start.Month == 2 && start.Day == DateTime.DaysInMonth(start.Year, 2);
        var endIsFebruaryEnd = end.Month == 2 && end.Day == DateTime.DaysInMonth(end.Year, 2);
        if (startIsFebruaryEnd && endIsFebruaryEnd) lastDay = 30;
        if (startIsFebruaryEnd || firstDay == 31) firstDay = 30;
        if (lastDay == 31 && firstDay >= 30) lastDay = 30;
        return (360 * (end.Year - start.Year) + 30 * (end.Month - start.Month) + lastDay - firstDay) / 360.0;
    }
}
