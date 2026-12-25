using Payroll.Domain;
using static Payroll.UnitTests.TestData;

namespace Payroll.UnitTests;

// TODO 3. People who join and leave: every rule has a first and a last day.
public class EmployeeTests
{
    [Fact]
    public void A_whole_month_is_paid_in_full()
    {
        Earnings pay = Salaried().EarningsFor(April);

        Assert.Equal(30, pay.Days);
        Assert.Equal(420_000m, pay.Gross);
    }

    [Theory]
    [InlineData(1, 30)]
    [InlineData(16, 15)]
    [InlineData(30, 1)]              // hired on the last day: one day's pay
    public void Somebody_who_joins_is_paid_from_that_day(int day, int days)
    {
        Employee joiner = Salaried(hired: On(2027, 4, day));

        Assert.Equal(days, joiner.EarningsFor(April).Days);
        Assert.Null(joiner.SkipReason(April));
    }

    [Fact]
    public void Somebody_who_starts_next_month_is_not_paid()
    {
        Employee joiner = Salaried(hired: On(2027, 5, 1));

        Assert.Equal("starts on 2027-05-01", joiner.SkipReason(April));
    }

    [Theory]
    [InlineData(1, 1)]               // left on the first day: one day's pay
    [InlineData(10, 10)]
    [InlineData(30, 30)]
    public void Somebody_who_leaves_is_paid_until_that_day(int day, int days)
    {
        Employee leaver = Salaried();
        leaver.RecordExit(On(2027, 4, day));

        Assert.Equal(days, leaver.EarningsFor(April).Days);
        Assert.Null(leaver.SkipReason(April));
    }

    [Fact]
    public void Somebody_who_left_last_month_is_not_paid()
    {
        Employee leaver = Salaried();
        leaver.RecordExit(On(2027, 3, 31));

        Assert.Equal("left on 2027-03-31", leaver.SkipReason(April));
    }

    [Fact]
    public void Nobody_leaves_twice()
    {
        Employee leaver = Salaried();
        leaver.RecordExit(On(2027, 4, 10));

        Assert.Throws<InvalidOperationException>(
            () => leaver.RecordExit(On(2027, 4, 20)));
    }

    [Fact]
    public void A_casual_worker_is_not_paid_for_days_before_the_hire_date()
    {
        // The timesheet says 20 days, but the person was here for 5
        Employee casual = Casual(days: 20, hired: On(2027, 4, 26));

        Assert.Equal(32_500m, casual.EarningsFor(April).Gross);
    }
}
