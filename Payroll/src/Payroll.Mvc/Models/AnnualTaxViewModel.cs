using Payroll.Domain;

namespace Payroll.Mvc.Models;

// The annual tax page (Week 14): the people, and the last row
public record AnnualTaxViewModel(int Year, List<AnnualTaxLine> Lines)
{
    public decimal Gross => Lines.Sum(l => l.Gross);
    public decimal Pension => Lines.Sum(l => l.Pension);
    public decimal Nhf => Lines.Sum(l => l.Nhf);
    public decimal Paye => Lines.Sum(l => l.Paye);
}
