namespace Payroll.Domain;

// A casual worker paid a daily rate for the days on this month's timesheet.
// Sahel Fresh Foods' (fictional) policy: casual staff pay PAYE but are not
// in the company pension scheme or NHF.
public sealed class DailyPaidEmployee : Employee
{
    public DailyPaidEmployee(string staffId, string name, string department,
        DateOnly hireDate, decimal annualRent, decimal dailyRate, int daysWorked)
        : base(staffId, name, department, hireDate, annualRent)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(dailyRate);
        ArgumentOutOfRangeException.ThrowIfNegative(daysWorked);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(daysWorked, 31);
        DailyRate = dailyRate;
        DaysWorked = daysWorked;
    }

    public decimal DailyRate { get; }
    public int DaysWorked { get; }   // from this month's timesheet

    public override string Kind => "Daily";

    public override Earnings EarningsFor(PayPeriod period)
    {
        // Never pay for days before the hire date or after the exit date,
        // whatever the timesheet says.
        int days = Math.Min(DaysWorked, DaysEmployed(period));
        decimal gross = Money.Kobo(DailyRate * days);
        return new Earnings(
            Days: days,
            Gross: gross,
            Pensionable: 0m,
            NhfBase: 0m,
            ContractMonthlyPay: gross);
    }
}
