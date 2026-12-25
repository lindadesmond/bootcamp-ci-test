namespace Payroll.Domain;

// Turns one employee's earnings into a payslip. It does not know or care
// which kind of employee it has: EarningsFor answers that (polymorphism).
// It is given its tax rules from outside (constructor injection).
public sealed class PayrollCalculator
{
    public const decimal PensionRate = 0.08m;          // employee
    public const decimal EmployerPensionRate = 0.10m;  // employer
    public const decimal NhfRate = 0.025m;

    private readonly ITaxRules _taxRules;

    public PayrollCalculator(ITaxRules taxRules)
    {
        _taxRules = taxRules;
    }

    public Payslip Calculate(Employee employee, PayPeriod period)
    {
        Earnings pay = employee.EarningsFor(period);
        decimal pension = Money.Kobo(pay.Pensionable * PensionRate);
        decimal nhf = Money.Kobo(pay.NhfBase * NhfRate);
        decimal paye = _taxRules.MonthlyPaye(pay.Gross, pension, nhf,
            employee.AnnualRent, pay.ContractMonthlyPay);
        decimal net = pay.Gross - pension - nhf - paye;
        decimal employerPension = Money.Kobo(pay.Pensionable * EmployerPensionRate);
        return new Payslip(employee, pay.Days, pay.Gross, pension, nhf, paye, net,
            employerPension);
    }
}
