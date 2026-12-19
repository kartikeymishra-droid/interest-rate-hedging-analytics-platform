namespace Hedging.Domain.Dates;

/// <summary>Simple US federal holiday calendar, including observed fixed-date holidays.</summary>
public static class UsHolidayCalendar
{
    /// <summary>Excludes weekends and federal holidays, including Juneteenth from 2021.</summary>
    public static bool IsBusinessDay(DateOnly date)
    {
        if (date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday) return false;
        var year = date.Year;
        // Next year's New Year can be observed on December 31.
        if (date == Observed(new(year, 1, 1)) ||
            (year < 9999 && date == Observed(new(year + 1, 1, 1)))) return false;
        return date != NthWeekday(year, 1, DayOfWeek.Monday, 3)
            && date != NthWeekday(year, 2, DayOfWeek.Monday, 3)
            && date != LastWeekday(year, 5, DayOfWeek.Monday)
            && (year < 2021 || date != Observed(new(year, 6, 19)))
            && date != Observed(new(year, 7, 4))
            && date != NthWeekday(year, 9, DayOfWeek.Monday, 1)
            && date != NthWeekday(year, 10, DayOfWeek.Monday, 2)
            && date != Observed(new(year, 11, 11))
            && date != NthWeekday(year, 11, DayOfWeek.Thursday, 4)
            && date != Observed(new(year, 12, 25));
    }

    /// <summary>Moves forward to a business day, or backward if following crosses a month boundary.</summary>
    public static DateOnly ModifiedFollowing(DateOnly date)
    {
        var adjusted = date;
        while (!IsBusinessDay(adjusted)) adjusted = adjusted.AddDays(1);
        if (adjusted.Month == date.Month) return adjusted;
        adjusted = date;
        while (!IsBusinessDay(adjusted)) adjusted = adjusted.AddDays(-1);
        return adjusted;
    }

    private static DateOnly Observed(DateOnly date) => date.DayOfWeek switch
    {
        DayOfWeek.Saturday => date.AddDays(-1),
        DayOfWeek.Sunday => date.AddDays(1),
        _ => date
    };

    private static DateOnly NthWeekday(int year, int month, DayOfWeek weekday, int occurrence)
    {
        var first = new DateOnly(year, month, 1);
        return first.AddDays(((int)weekday - (int)first.DayOfWeek + 7) % 7 + 7 * (occurrence - 1));
    }

    private static DateOnly LastWeekday(int year, int month, DayOfWeek weekday)
    {
        var last = new DateOnly(year, month, DateTime.DaysInMonth(year, month));
        return last.AddDays(-(((int)last.DayOfWeek - (int)weekday + 7) % 7));
    }
}
