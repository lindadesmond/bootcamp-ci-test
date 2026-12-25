namespace Payroll.Domain;

// What one employee earned in a period, before deductions. Each kind of
// employee works this out its own way (see EarningsFor).
public record Earnings(
    int Days,
    decimal Gross,
    decimal Pensionable,         // the part pension is taken on
    decimal NhfBase,             // the part NHF is taken on (0 if not a member)
    decimal ContractMonthlyPay); // used for the minimum-wage test

public record Payslip(
    Employee Employee,
    int Days,
    decimal Gross,
    decimal Pension,
    decimal Nhf,
    decimal Paye,
    decimal Net,
    decimal EmployerPension)
{
    // The figures without the Employee object: what history and analytics keep.
    public PayslipLine ToLine() => new(Employee.StaffId, Employee.Name,
        Employee.Department, Employee.Kind, Days, Gross, Pension, Nhf, Paye, Net,
        EmployerPension);
}

// One line of a saved payroll run.
public record PayslipLine(
    string StaffId,
    string Name,
    string Department,
    string Kind,
    int Days,
    decimal Gross,
    decimal Pension,
    decimal Nhf,
    decimal Paye,
    decimal Net,
    decimal EmployerPension);

// A finished month as history keeps it.
public record RunSummary(PayPeriod Period, List<PayslipLine> Payslips);

public record RunTotals(
    int People,
    decimal Gross,
    decimal Pension,
    decimal EmployerPension,
    decimal Nhf,
    decimal Paye,
    decimal Net);

// Everything an employee source could read, and what it could not.
public record EmployeeBatch(List<Employee> Employees, List<string> Rejected);

// The finished run, handed to a report.
public record PayrollResult(
    PayPeriod Period,
    List<Payslip> Payslips,
    List<string> NotPaid,
    List<string> Rejected,
    RunTotals Totals)
{
    public RunSummary ToSummary()
    {
        List<PayslipLine> lines = [];
        foreach (Payslip p in Payslips)
        {
            lines.Add(p.ToLine());
        }
        return new RunSummary(Period, lines);
    }
}
