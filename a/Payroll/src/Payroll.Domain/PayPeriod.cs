namespace Payroll.Domain;

// One pay month. The only ways to make one are the constructor and Parse,
// and both refuse a month the rules do not cover, so every PayPeriod in the
// program is valid.
public sealed class PayPeriod
{
    public const int FirstYear = 2026;   // Nigeria Tax Act 2025 applies from 2026

    public PayPeriod(int year, int month)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(year, FirstYear);
        Start = new DateOnly(year, month, 1);   // month 13 throws here
        End = Start.AddMonths(1).AddDays(-1);
    }

    public DateOnly Start { get; }
    public DateOnly End { get; }
    public int Days => End.Day;
    public string Key => Start.ToString("yyyy-MM");   // "2027-01": file names

    // "2027-01" -> January 2027. Bad text is an expected problem (someone
    // typed it), so it is a failed Result, not an exception.
    public static Result<PayPeriod> Parse(string text)
    {
        string[] parts = text.Split('-');
        if (parts.Length != 2
            || !int.TryParse(parts[0], out int year)
            || !int.TryParse(parts[1], out int month)
            || year < FirstYear || month < 1 || month > 12)
        {
            return Result<PayPeriod>.Failure("period.format",
                $"month must look like 2027-01 (2026 or later), not '{text}'");
        }
        return Result<PayPeriod>.Success(new PayPeriod(year, month));
    }

    public override string ToString() => Start.ToString("MMMM yyyy");
}
