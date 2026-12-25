#:package xunit.v3.mtp-v2@3.2.2
#:property UseMicrosoftTestingPlatformRunner=true
#:property PublishAot=false
// The tests of Week 15, example 1.   dotnet run PensionTests.cs
// One of them is red - and so is the pipeline. Repair the CODE, not the
// test, and push: green.
using Xunit;

public static class Pension
{
    // 8% of basic, housing and transport - not of the other pay
    public static decimal Employee(decimal basic, decimal housing,
        decimal transport, decimal other) =>
        Math.Round((basic + housing + transport + other) * 0.08m, 2);
}

public class PensionTests
{
    [Fact]
    public void Eight_percent_of_the_three_parts()
    {
        decimal pension = Pension.Employee(250_000m, 100_000m, 50_000m, 0m);

        Assert.Equal(32_000m, pension);
    }

    [Fact]
    public void Other_pay_does_not_count()
    {
        decimal pension = Pension.Employee(250_000m, 100_000m, 50_000m,
            other: 20_000m);

        Assert.Equal(32_000m, pension);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(100, 8)]
    [InlineData(70_000, 5_600)]
    public void Several_rows_one_test(int basic, int expected)
    {
        Assert.Equal(expected, Pension.Employee(basic, 0m, 0m, 0m));
    }
}
