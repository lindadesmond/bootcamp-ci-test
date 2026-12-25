using System.Globalization;
using System.Text;
using Payroll.Domain;

namespace Payroll.Storage;

// The file the bank needs to pay salaries: one line per payslip.
public sealed class CsvBankFile
{
    private readonly string _folder;

    public CsvBankFile(string folder)
    {
        _folder = folder;
    }

    // Writes history/2027-01-bank.csv and returns its path.
    public async Task<string> WriteAsync(RunSummary run)
    {
        StringBuilder csv = new();
        csv.AppendLine("StaffId,Name,Department,NetPay");
        foreach (PayslipLine p in run.Payslips)
        {
            csv.AppendLine(string.Join(',', Field(p.StaffId), Field(p.Name),
                Field(p.Department),
                p.Net.ToString("0.00", CultureInfo.InvariantCulture)));
        }
        Directory.CreateDirectory(_folder);
        string path = Path.Combine(_folder, $"{run.Period.Key}-bank.csv");
        await File.WriteAllTextAsync(path, csv.ToString());
        return path;
    }

    // One CSV field. A value holding a comma, a quote or a line break goes in
    // quotes, with each quote doubled: Okafor, "Ify" -> "Okafor, ""Ify"""
    public static string Field(string value)
    {
        if (value.IndexOfAny([',', '"', '\n', '\r']) < 0)
        {
            return value;
        }
        return "\"" + value.Replace("\"", "\"\"") + "\"";
    }
}
