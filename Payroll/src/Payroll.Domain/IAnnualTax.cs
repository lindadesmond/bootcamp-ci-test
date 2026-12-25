namespace Payroll.Domain;

// One person's year: what the employer tells the state's tax office in the
// annual PAYE return (Week 14)
public record AnnualTaxLine(string StaffId, string Name, int Months,
    decimal Gross, decimal Pension, decimal Nhf, decimal Paye);

// A port: the year's payslips, added up for each person
public interface IAnnualTax
{
    // In staff id order; empty when no month of that year is paid
    Task<List<AnnualTaxLine>> ForYearAsync(int year,
        CancellationToken cancellationToken = default);
}
