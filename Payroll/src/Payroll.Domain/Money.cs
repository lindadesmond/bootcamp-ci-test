namespace Payroll.Domain;

public static class Money
{
    // Round to kobo the payroll way: 0.005 goes up.
    public static decimal Kobo(decimal amount) =>
        Math.Round(amount, 2, MidpointRounding.AwayFromZero);
}
