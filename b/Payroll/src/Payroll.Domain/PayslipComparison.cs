namespace Payroll.Domain;

// Compares two lists of payslips, field by field. Used to check that the C#
// calculator and usp_RunMonthlyPayroll pay everybody the same.
public static class PayslipComparison
{
    public static List<string> Differences(List<PayslipLine> expected,
        List<PayslipLine> actual)
    {
        Dictionary<string, PayslipLine> others = actual.ToDictionary(
            p => p.StaffId);
        List<string> differences = [];
        foreach (PayslipLine p in expected)
        {
            if (!others.Remove(p.StaffId, out PayslipLine? q))
            {
                differences.Add($"{p.StaffId}: only in the first list");
                continue;
            }
            // Records compare every field with ==: Days, Gross, ... Net
            if (p != q)
            {
                differences.Add($"{p.StaffId}: {p} <> {q}");
            }
        }
        foreach (string staffId in others.Keys.Order())
        {
            differences.Add($"{staffId}: only in the second list");
        }
        return differences;
    }
}
