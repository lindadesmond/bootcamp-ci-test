using System.Text.Json;
using Payroll.Domain;

namespace Payroll.Storage;

// Employees kept in one JSON file: salaried and daily-paid together, each
// object tagged with its "kind". It is also an IEmployeeSource, so a payroll
// run can read from it instead of the CSV files.
public sealed class JsonEmployeeRepository : IEmployeeSource
{
    private readonly string _path;

    public JsonEmployeeRepository(string path)
    {
        _path = path;
    }

    public async Task SaveAsync(List<Employee> employees)
    {
        List<EmployeeRecord> records = [];
        foreach (Employee employee in employees)
        {
            records.Add(EmployeeMapper.ToRecord(employee));
        }
        await File.WriteAllTextAsync(_path, JsonSerializer.Serialize(records,
            JsonDefaults.Options));
    }

    public async Task<EmployeeBatch> LoadAsync()
    {
        List<EmployeeRecord?> records;
        try
        {
            string json = await File.ReadAllTextAsync(_path);
            records = JsonSerializer.Deserialize<List<EmployeeRecord?>>(json,
                JsonDefaults.Options) ?? [];
        }
        catch (IOException ex)
            when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            throw new PayrollDataException(_path, "file not found", ex);
        }
        catch (JsonException ex)
        {
            // Translate: the caller knows nothing about JSON, only that this
            // file is unusable. The original stays inside as InnerException.
            throw new PayrollDataException(_path,
                $"not valid employee JSON near line {ex.LineNumber + 1}", ex);
        }

        List<Employee> employees = [];
        List<string> rejected = [];
        for (int i = 0; i < records.Count; i++)
        {
            EmployeeRecord? record = records[i];
            if (record is null)
            {
                rejected.Add($"{Path.GetFileName(_path)} item {i + 1}: empty");
                continue;
            }
            Result<Employee> employee = EmployeeMapper.ToDomain(record);
            if (!employee.IsSuccess)
            {
                rejected.Add($"{Path.GetFileName(_path)} item {i + 1}: " +
                    $"{record.StaffId}: {employee.Error!.Message}");
                continue;
            }
            employees.Add(employee.Value);
        }
        return new EmployeeBatch(employees, rejected);
    }
}
