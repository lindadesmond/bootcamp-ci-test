namespace Payroll.Domain;

// Paid a monthly salary. Joiners and leavers get the share of each pay item
// for the calendar days they were employed (Week 2's rule).
public sealed class SalariedEmployee : Employee
{
    public SalariedEmployee(string staffId, string name, string department,
        DateOnly hireDate, decimal annualRent, decimal basic, decimal housing,
        decimal transport, decimal other, bool joinsNhf)
        : base(staffId, name, department, hireDate, annualRent)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(basic);
        ArgumentOutOfRangeException.ThrowIfNegative(housing);
        ArgumentOutOfRangeException.ThrowIfNegative(transport);
        ArgumentOutOfRangeException.ThrowIfNegative(other);
        Basic = basic;
        Housing = housing;
        Transport = transport;
        Other = other;
        JoinsNhf = joinsNhf;
    }

    public decimal Basic { get; }
    public decimal Housing { get; }
    public decimal Transport { get; }
    public decimal Other { get; }
    public bool JoinsNhf { get; }
    public decimal MonthlyPay => Basic + Housing + Transport + Other;

    public override string Kind => "Salaried";

    public override Earnings EarningsFor(PayPeriod period)
    {
        int days = DaysEmployed(period);
        decimal share = (decimal)days / period.Days;
        decimal basic = Money.Kobo(Basic * share);
        decimal housing = Money.Kobo(Housing * share);
        decimal transport = Money.Kobo(Transport * share);
        decimal other = Money.Kobo(Other * share);
        return new Earnings(
            Days: days,
            Gross: basic + housing + transport + other,
            Pensionable: basic + housing + transport,
            NhfBase: JoinsNhf ? basic : 0m,
            ContractMonthlyPay: MonthlyPay);
    }
}
