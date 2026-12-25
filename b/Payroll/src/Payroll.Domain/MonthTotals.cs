namespace Payroll.Domain;

// One paid month's totals - no names, no individual pay. A Domain record
// (Week 8) because IPayRunStore, a Domain port, hands it back.
public record MonthTotals(
    string Month,
    int People,
    decimal Gross,
    decimal Paye,
    decimal Pension,
    decimal Nhf,
    decimal Net,
    decimal EmployerCost);
