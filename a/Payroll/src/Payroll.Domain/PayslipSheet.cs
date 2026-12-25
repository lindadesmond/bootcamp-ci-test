namespace Payroll.Domain;

public record PayslipAmount(string Label, decimal Amount);

// Everything that is printed on one payslip (Week 13), worked out before any
// PDF library is involved: the checks can read it, and another library (or a
// web page) could draw it.
public sealed record PayslipSheet(
    string Employer,
    string StaffId,
    string Name,
    PayPeriod Period,
    string Department,
    int Days,
    decimal Gross,
    List<PayslipAmount> Deductions,
    decimal Net,
    decimal EmployerPension,
    List<PayslipAmount> YearToDate)
{
    public decimal TotalDeductions => Deductions.Sum(d => d.Amount);

    // payslip-SF001-2027-03.pdf
    public string FileName => $"payslip-{StaffId}-{Period.Key}.pdf";

    // `history` is all the person's payslips. Null: not paid that month.
    public static PayslipSheet? From(string employer, EmployeeProfile person,
        List<PayslipHistoryLine> history, PayPeriod period)
    {
        PayslipHistoryLine? line = history
            .SingleOrDefault(p => p.Month == period.Key);
        if (line is null)
        {
            return null;
        }
        // The year so far: January up to and including THIS month - a
        // payslip printed again in June must not change
        List<PayslipHistoryLine> year = history
            .Where(p => p.Month.StartsWith($"{period.Start.Year}-")
                && string.CompareOrdinal(p.Month, period.Key) <= 0)
            .ToList();
        return new PayslipSheet(employer, person.StaffId, person.Name,
            period, line.Department, line.Days, line.Gross,
            [
                new("Pension (employee)", line.Pension),
                new("National Housing Fund", line.Nhf),
                new("PAYE tax", line.Paye),
            ],
            line.Net,
            line.EmployerPension,
            [
                new("Gross", year.Sum(p => p.Gross)),
                new("Pension", year.Sum(p => p.Pension)),
                new("PAYE", year.Sum(p => p.Paye)),
                new("Net", year.Sum(p => p.Net)),
            ]);
    }
}

// Two ports: Payroll.Reports answers them. byte[]: the files are small.
public interface IPayslipDocument
{
    byte[] Create(PayslipSheet sheet);
}

public interface IRunWorkbook
{
    byte[] Create(string employer, RunSummary run);
}
