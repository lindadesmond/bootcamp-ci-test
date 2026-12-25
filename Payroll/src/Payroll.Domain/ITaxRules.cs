namespace Payroll.Domain;

// What the payroll needs from a tax system, and nothing more. The calculator
// depends on this interface, not on any one year's law, so a new Act means a
// new class - not changes all over the program.
public interface ITaxRules
{
    // PAYE for one month, from that month's pay and deductions.
    decimal MonthlyPaye(decimal gross, decimal pension, decimal nhf,
        decimal annualRent, decimal contractMonthlyPay);
}
