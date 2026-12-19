using Hedging.Domain.Dates;

namespace Hedging.Domain.Tests;

public class DateConventionTests
{
    [Fact]
    public void Actual360CountsLeapDay()
    {
        Assert.Equal(2.0 / 360, DayCount.YearFraction(new(2024, 2, 28), new(2024, 3, 1), DayCountConvention.Actual360), 14);
    }

    [Theory]
    [InlineData(2024, 1, 31, 2024, 2, 29, 29)]
    [InlineData(2024, 2, 29, 2024, 3, 31, 30)]
    [InlineData(2023, 2, 28, 2024, 2, 29, 360)]
    [InlineData(2024, 4, 30, 2024, 5, 31, 30)]
    public void Thirty360UsesUsBondBasis(int y1, int m1, int d1, int y2, int m2, int d2, int days)
    {
        Assert.Equal(days / 360.0, DayCount.YearFraction(new(y1, m1, d1), new(y2, m2, d2), DayCountConvention.Thirty360Us), 14);
    }

    [Fact]
    public void ReversedAccrualIsRejected()
    {
        Assert.Throws<ArgumentException>(() => DayCount.YearFraction(new(2024, 2, 1), new(2024, 1, 1), DayCountConvention.Actual360));
    }

    [Theory]
    [InlineData(2024, 7, 4)]
    [InlineData(2024, 11, 28)]
    [InlineData(2024, 6, 19)]
    [InlineData(2021, 6, 18)]
    [InlineData(2021, 12, 31)]
    [InlineData(2024, 1, 15)]
    [InlineData(2024, 2, 19)]
    [InlineData(2024, 5, 27)]
    [InlineData(2024, 9, 2)]
    [InlineData(2024, 10, 14)]
    [InlineData(2024, 11, 11)]
    [InlineData(2024, 12, 25)]
    public void FederalHolidaysAreNotBusinessDays(int year, int month, int day)
    {
        Assert.False(UsHolidayCalendar.IsBusinessDay(new(year, month, day)));
    }

    [Fact]
    public void ModifiedFollowingMovesBackWhenFollowingCrossesMonth()
    {
        Assert.Equal(new DateOnly(2024, 8, 30), UsHolidayCalendar.ModifiedFollowing(new(2024, 8, 31)));
        Assert.Equal(new DateOnly(2024, 7, 5), UsHolidayCalendar.ModifiedFollowing(new(2024, 7, 4)));
    }

    [Fact]
    public void MonthlySchedulePreservesEndOfMonthAndHasShortFinalStub()
    {
        var schedule = Schedule.Generate(new(2024, 1, 31), new(2024, 5, 15), 1, DayCountConvention.Actual360);
        Assert.Equal(4, schedule.Count);
        Assert.Equal(new DateOnly(2024, 2, 29), schedule[0].EndDate);
        Assert.Equal(new DateOnly(2024, 3, 29), schedule[1].EndDate);
        Assert.Equal(new DateOnly(2024, 4, 30), schedule[2].EndDate);
        Assert.Equal(new DateOnly(2024, 5, 15), schedule[3].EndDate);
        for (var index = 1; index < schedule.Count; index++)
            Assert.Equal(schedule[index - 1].EndDate, schedule[index].StartDate);
        Assert.All(schedule, period => Assert.True(period.AccrualFactor > 0));
    }

    [Fact]
    public void ScheduleUsesOriginalAnchorRatherThanDriftingInFebruary()
    {
        var schedule = Schedule.Generate(new(2024, 1, 30), new(2024, 4, 30), 1, DayCountConvention.Actual360);
        Assert.Equal(new DateOnly(2024, 3, 29), schedule[1].EndDate);
        Assert.Equal(new DateOnly(2024, 4, 30), schedule[2].EndDate);
    }

    [Fact]
    public void InvalidSchedulesAreRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Schedule.Generate(new(2024, 1, 1), new(2025, 1, 1), 0, DayCountConvention.Actual360));
        Assert.Throws<ArgumentException>(() => Schedule.Generate(new(2024, 1, 1), new(2024, 1, 1), 3, DayCountConvention.Actual360));
    }
}
