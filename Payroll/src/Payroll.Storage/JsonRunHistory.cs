using System.Text.Json;
using Payroll.Domain;

namespace Payroll.Storage;

// What one saved month looks like on disk: history/2027-01.json
internal sealed record RunRecord(string Period, List<PayslipLine> Payslips);

// Keeps each finished month as a JSON file in one folder.
public sealed class JsonRunHistory : IRunHistory
{
    private readonly string _folder;

    public JsonRunHistory(string folder)
    {
        _folder = folder;
    }

    public async Task SaveAsync(RunSummary run)
    {
        Directory.CreateDirectory(_folder);
        RunRecord record = new(run.Period.Key, run.Payslips);
        string path = Path.Combine(_folder, $"{run.Period.Key}.json");
        await File.WriteAllTextAsync(path,
            JsonSerializer.Serialize(record, JsonDefaults.Options));
    }

    public async Task<List<RunSummary>> LoadAllAsync()
    {
        if (!Directory.Exists(_folder))
        {
            throw new PayrollDataException(_folder,
                "no saved runs yet: run a month first");
        }
        List<RunSummary> runs = [];
        foreach (string file in Directory.GetFiles(_folder, "*.json").Order())
        {
            RunRecord? record;
            try
            {
                record = JsonSerializer.Deserialize<RunRecord>(
                    await File.ReadAllTextAsync(file), JsonDefaults.Options);
            }
            catch (JsonException ex)
            {
                throw new PayrollDataException(file,
                    $"not a saved payroll run (line {ex.LineNumber + 1})", ex);
            }
            Result<PayPeriod> period = PayPeriod.Parse(record?.Period ?? "");
            if (record is null || !period.IsSuccess)
            {
                throw new PayrollDataException(file, "no valid period in the file");
            }
            runs.Add(new RunSummary(period.Value, record.Payslips));
        }
        return runs;
    }
}
