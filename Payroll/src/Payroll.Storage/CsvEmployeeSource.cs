using System.Globalization;
using Payroll.Domain;

namespace Payroll.Storage;

// Reads salaried.csv and casual.csv from one folder. Each row becomes a
// record, then the mapper builds the Employee. Problems with one row are
// failed Results (the row is rejected); a missing file or a wrong header
// means the folder cannot be used at all (PayrollDataException).
public sealed class CsvEmployeeSource : IEmployeeSource
{
    public const string SalariedHeader = "StaffId,Name,Department,Status," +
        "HireDate,ExitDate,Basic,Housing,Transport,Other,AnnualRent,JoinsNhf";
    public const string CasualHeader = "StaffId,Name,Department,Status," +
        "HireDate,ExitDate,DailyRate,DaysWorked,AnnualRent";

    private static readonly CultureInfo Csv = CultureInfo.InvariantCulture;
    private readonly string _folder;

    public CsvEmployeeSource(string folder)
    {
        _folder = folder;
    }

    public async Task<EmployeeBatch> LoadAsync()
    {
        List<Employee> employees = [];
        List<string> rejected = [];
        Dictionary<string, string> seen = [];   // staff id -> where it was read
        await ReadAsync("salaried.csv", SalariedHeader, ParseSalaried, seen,
            employees, rejected);
        await ReadAsync("casual.csv", CasualHeader, ParseCasual, seen, employees,
            rejected);
        return new EmployeeBatch(employees, rejected);
    }

    private async Task ReadAsync(string file, string header,
        Func<string[], Result<EmployeeRecord>> parse,
        Dictionary<string, string> seen, List<Employee> employees,
        List<string> rejected)
    {
        string path = Path.Combine(_folder, file);
        if (!File.Exists(path))
        {
            throw new PayrollDataException(path, "file not found");
        }
        string[] lines = await File.ReadAllLinesAsync(path);
        if (lines.Length == 0 || lines[0].Trim() != header)
        {
            throw new PayrollDataException(path, "the first line must be: " + header);
        }
        int fieldCount = header.Split(',').Length;
        for (int i = 1; i < lines.Length; i++)
        {
            if (string.IsNullOrWhiteSpace(lines[i]))
            {
                continue;
            }
            string where = $"{file} line {i + 1}";
            string[] f = lines[i].Split(',');
            for (int k = 0; k < f.Length; k++)
            {
                f[k] = f[k].Trim();
            }
            if (f.Length != fieldCount)
            {
                rejected.Add($"{where}: expected {fieldCount} fields, " +
                    $"found {f.Length}");
                continue;
            }
            if (seen.TryGetValue(f[0], out string? first))
            {
                rejected.Add($"{where}: {f[0]}: duplicate staff id " +
                    $"(already on {first})");
                continue;
            }
            Result<EmployeeRecord> record = parse(f);
            Result<Employee> employee = record.IsSuccess
                ? EmployeeMapper.ToDomain(record.Value)
                : Result<Employee>.Failure(record.Error!);
            if (!employee.IsSuccess)
            {
                rejected.Add($"{where}: {f[0]}: {employee.Error!.Message}");
                continue;
            }
            seen.Add(f[0], where);
            employees.Add(employee.Value);
        }
    }

    // StaffId,Name,Department,Status,HireDate,ExitDate,
    // Basic,Housing,Transport,Other,AnnualRent,JoinsNhf
    private static Result<EmployeeRecord> ParseSalaried(string[] f)
    {
        Result<Common> common = ParseCommon(f);
        if (!common.IsSuccess)
        {
            return Result<EmployeeRecord>.Failure(common.Error!);
        }
        if (!TryMoney(f[6], out decimal basic)
            || !TryMoney(f[7], out decimal housing)
            || !TryMoney(f[8], out decimal transport)
            || !TryMoney(f[9], out decimal other)
            || !TryMoney(f[10], out decimal rent))
        {
            return Bad("pay and rent must be numbers of 0 or more");
        }
        if (f[11] != "Y" && f[11] != "N")
        {
            return Bad("JoinsNhf must be Y or N");
        }
        Common c = common.Value;
        return Result<EmployeeRecord>.Success(new SalariedRecord(f[0], f[1], f[2],
            c.Status, c.Hired, c.Left, rent, basic, housing, transport, other,
            f[11] == "Y"));
    }

    // StaffId,Name,Department,Status,HireDate,ExitDate,
    // DailyRate,DaysWorked,AnnualRent
    private static Result<EmployeeRecord> ParseCasual(string[] f)
    {
        Result<Common> common = ParseCommon(f);
        if (!common.IsSuccess)
        {
            return Result<EmployeeRecord>.Failure(common.Error!);
        }
        if (!TryMoney(f[6], out decimal rate) || !TryMoney(f[8], out decimal rent))
        {
            return Bad("daily rate and rent must be numbers of 0 or more");
        }
        if (!int.TryParse(f[7], out int days) || days < 0 || days > 31)
        {
            return Bad($"days worked must be 0 to 31, not '{f[7]}'");
        }
        Common c = common.Value;
        return Result<EmployeeRecord>.Success(new DailyPaidRecord(f[0], f[1], f[2],
            c.Status, c.Hired, c.Left, rent, rate, days));
    }

    private sealed record Common(EmploymentStatus Status, DateOnly Hired,
        DateOnly? Left);

    // The columns both files share: id, name, department, status and dates.
    private static Result<Common> ParseCommon(string[] f)
    {
        if (f[0] == "" || f[1] == "" || f[2] == "")
        {
            return Result<Common>.Failure("csv.value",
                "staff id, name and department are required");
        }
        if (!Enum.TryParse(f[3], ignoreCase: true, out EmploymentStatus status)
            || int.TryParse(f[3], out _))
        {
            return Result<Common>.Failure("csv.value", $"unknown status '{f[3]}'");
        }
        if (!TryDate(f[4], out DateOnly hired))
        {
            return Result<Common>.Failure("csv.value",
                $"hire date '{f[4]}' is not a real yyyy-MM-dd date");
        }
        DateOnly? left = null;
        if (f[5] != "")
        {
            if (!TryDate(f[5], out DateOnly exit) || exit < hired)
            {
                return Result<Common>.Failure("csv.value",
                    $"exit date '{f[5]}' is not a real date on or after hiring");
            }
            left = exit;
        }
        return Result<Common>.Success(new Common(status, hired, left));
    }

    private static Result<EmployeeRecord> Bad(string message) =>
        Result<EmployeeRecord>.Failure("csv.value", message);

    private static bool TryDate(string text, out DateOnly date) =>
        DateOnly.TryParseExact(text, "yyyy-MM-dd", Csv, DateTimeStyles.None,
            out date);

    private static bool TryMoney(string text, out decimal amount) =>
        decimal.TryParse(text, NumberStyles.AllowDecimalPoint, Csv, out amount)
        && amount >= 0;
}
