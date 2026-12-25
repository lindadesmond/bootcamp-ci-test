using Payroll.Domain;

namespace Payroll.UnitTests;

// TODO 2. Text that people type: good, bad and nearly good.
public class PayPeriodTests
{
    [Theory]
    [InlineData("2027-01", 31)]
    [InlineData("2027-02", 28)]
    [InlineData("2028-02", 29)]      // a leap year
    [InlineData("2027-12", 31)]
    [InlineData("2026-01", 31)]      // the first month the Act covers
    public void Reads_a_month(string text, int days)
    {
        Result<PayPeriod> period = PayPeriod.Parse(text);

        Assert.True(period.IsSuccess);
        Assert.Equal(text, period.Value.Key);
        Assert.Equal(days, period.Value.Days);
    }

    [Theory]
    [InlineData("")]
    [InlineData("March")]
    [InlineData("2027")]
    [InlineData("2027-00")]
    [InlineData("2027-13")]
    [InlineData("2025-12")]          // before the Act
    [InlineData("2027-01-15")]
    public void Refuses_what_is_not_a_month(string text)
    {
        Result<PayPeriod> period = PayPeriod.Parse(text);

        Assert.False(period.IsSuccess);
        Assert.Equal("period.format", period.Error!.Code);
    }

    // The constructor is for programmers: a mistake there is a bug, so it
    // throws
    [Fact]
    public void The_constructor_throws_for_a_year_before_the_act()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new PayPeriod(2025, 12));
    }
}
