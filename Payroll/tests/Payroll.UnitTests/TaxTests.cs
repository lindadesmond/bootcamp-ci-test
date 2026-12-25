using Payroll.Domain;

namespace Payroll.UnitTests;

// TODO 1. The expected figures come from the ACT, worked out by hand - never
// from our own code, or the test would only say "it does what it does".
public class TaxTests
{
    private readonly NigeriaTaxRules2025 _rules = new();

    // The edges of the bands: that is where mistakes live
    [Theory]
    [InlineData(0, 0)]
    [InlineData(800_000, 0)]                 // the first 800,000 is free
    [InlineData(800_100, 15)]                // 15% of the next 100
    [InlineData(3_000_000, 330_000)]         // 15% of 2,200,000
    [InlineData(12_000_000, 1_950_000)]      // + 18% of 9,000,000
    [InlineData(25_000_000, 4_680_000)]      // + 21% of 13,000,000
    [InlineData(50_000_000, 10_430_000)]     // + 23% of 25,000,000
    [InlineData(60_000_000, 13_030_000)]     // + 26% of the rest
    public void Each_band_has_its_own_rate(int chargeable, int expected)
    {
        Assert.Equal(expected, NigeriaTaxRules2025.AnnualTax(chargeable));
    }

    [Fact]
    public void The_minimum_wage_pays_no_tax()
    {
        // 200,000 this month, but the contract is for exactly 70,000
        Assert.Equal(0m, _rules.MonthlyPaye(200_000m, 0m, 0m, 0m, 70_000m));
    }

    [Fact]
    public void One_naira_more_than_the_minimum_wage_does()
    {
        Assert.True(_rules.MonthlyPaye(200_000m, 0m, 0m, 0m, 70_001m) > 0m);
    }

    [Fact]
    public void Rent_relief_stops_at_500_000()
    {
        // 20% of 2,500,000 is the most; 20% of 9,000,000 is not more
        decimal most = _rules.MonthlyPaye(1_000_000m, 0m, 0m, 2_500_000m,
            1_000_000m);

        decimal rich = _rules.MonthlyPaye(1_000_000m, 0m, 0m, 9_000_000m,
            1_000_000m);

        Assert.Equal(155_000m, most);
        Assert.Equal(most, rich);
    }
}
