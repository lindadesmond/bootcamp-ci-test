namespace Payroll.Domain;

// Personal income tax under the Nigeria Tax Act 2025 (in force from 2026).
public sealed class NigeriaTaxRules2025 : ITaxRules
{
    public const decimal RentReliefRate = 0.20m;
    public const decimal RentReliefCap = 500_000m;
    public const decimal MinimumWage = 80_000m;
    public const decimal TopRate = 0.26m;
    private static readonly decimal[] BandSizes =
        [800_000m, 2_200_000m, 9_000_000m, 13_000_000m, 25_000_000m];
    private static readonly decimal[] BandRates =
        [0.00m, 0.15m, 0.18m, 0.21m, 0.23m];

    public decimal MonthlyPaye(decimal gross, decimal pension, decimal nhf,
        decimal annualRent, decimal contractMonthlyPay)
    {
        if (contractMonthlyPay <= MinimumWage)
        {
            return 0m;
        }
        decimal rentRelief = Math.Min(annualRent * RentReliefRate, RentReliefCap);
        decimal chargeable = (gross - pension - nhf) * 12 - rentRelief;
        return Money.Kobo(AnnualTax(chargeable < 0 ? 0 : chargeable) / 12);
    }

    // Yearly tax: each band's rate on the part of the income inside the band.
    public static decimal AnnualTax(decimal chargeable)
    {
        decimal tax = 0m;
        decimal remaining = chargeable;
        for (int i = 0; i < BandSizes.Length; i++)
        {
            decimal inThisBand = Math.Min(remaining, BandSizes[i]);
            tax += inThisBand * BandRates[i];
            remaining -= inThisBand;
        }
        return tax + remaining * TopRate;
    }
}
