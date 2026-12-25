using System.Text.Json;
using Payroll.Domain;
using Payroll.Storage;

namespace Payroll.Checks;

// Known answers for Payroll.Domain, Payroll.Storage (this file) and
// Payroll.Data (Checks.Database.cs): dotnet run (here).
// Week 15 replaces this project with a real xUnit test project.
public static partial class Checks
{
    private static int _passed;
    private static int _failed;
    private static readonly PayPeriod Jan = new(2027, 1);
    private static readonly PayPeriod Feb = new(2027, 2);
    private static readonly PayrollCalculator Calc = new(new NigeriaTaxRules2025());

    public static async Task<int> RunAllAsync()
    {
        _passed = 0;
        _failed = 0;
        string temp = Path.Combine(Path.GetTempPath(), "payroll-checks-" +
            Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temp);
        Section("Weeks 3-4: the domain and the files");
        try
        {
            Week3StillHolds();
            Analytics();
            ResultsAndErrors();
            await StorageAsync(temp);
        }
        finally
        {
            // Runs whether the checks passed, failed or crashed.
            Directory.Delete(temp, recursive: true);
        }
        await DatabaseAsync();
        Week8();
        Console.WriteLine();
        Console.WriteLine($"{_passed} passed, {_failed} failed");
        return _failed == 0 ? 0 : 1;
    }

    private static void Week3StillHolds()
    {
        Expect("Amaka net pay", 335_935.00m, () => Calc.Calculate(Amaka(), Jan).Net);
        Expect("Sunday's PAYE", 11_450.00m, () => Calc.Calculate(Sunday(), Jan).Paye);
        Expect("Employees know their department", "Finance",
            () => Amaka().Department);
        ExpectRefused<ArgumentException>("An empty department is refused",
            () => new DailyPaidEmployee("T2", "Test", " ", new DateOnly(2020, 1, 1),
                0m, 5000m, 10));
        Expect("A payslip line keeps department and kind", "Warehouse Daily",
            () =>
            {
                PayslipLine line = Calc.Calculate(Sunday(), Jan).ToLine();
                return $"{line.Department} {line.Kind}";
            });
    }

    // Monday: LINQ, Dictionary and HashSet over saved runs
    private static void Analytics()
    {
        RunSummary jan = new(Jan, [
            Line("SF001", "Finance", 420_000m, 45_815m, 335_935m, 40_000m),
            Line("SF002", "Operations", 70_000m, 0m, 67_600m, 3_000m),
            Line("CW001", "Warehouse", 143_000m, 11_450m, 131_550m, 0m),
            Line("CW002", "Warehouse", 60_000m, 0m, 60_000m, 0m)]);
        RunSummary feb = new(Feb, [
            Line("SF001", "Finance", 420_000m, 45_815m, 335_935m, 40_000m),
            Line("CW001", "Warehouse", 130_000m, 9_500m, 120_500m, 0m),
            Line("CW002", "Warehouse", 54_000m, 0m, 54_000m, 0m),
            Line("CW007", "Warehouse", 90_000m, 3_500m, 86_500m, 0m)]);

        Expect("Cost by department: one line per department", 3,
            () => PayrollAnalytics.CostByDepartment(jan).Count);
        Expect("Cost by department: most expensive first", "Finance 460,000.00",
            () =>
            {
                DepartmentCost top = PayrollAnalytics.CostByDepartment(jan)[0];
                return $"{top.Department} {top.EmployerCost:N2}";
            });
        Expect("Cost by department: Warehouse adds up its people", "2 203,000.00",
            () =>
            {
                DepartmentCost w = PayrollAnalytics.CostByDepartment(jan)
                    .Single(d => d.Department == "Warehouse");
                return $"{w.People} {w.Gross:N2}";
            });
        Expect("Top 2 earners by net pay", "SF001 CW001",
            () => string.Join(' ', PayrollAnalytics.TopEarners(jan, 2)
                .Select(p => p.StaffId)));
        Expect("Paid but no PAYE", "CW002 SF002",
            () => string.Join(' ', PayrollAnalytics.NoPaye(jan)));
        Expect("Movements: newly paid in February", "CW007",
            () => string.Join(' ', PayrollAnalytics.Movements(jan, feb).Joined));
        Expect("Movements: not paid in February", "SF002",
            () => string.Join(' ', PayrollAnalytics.Movements(jan, feb).Left));
        Expect("Monthly cost: oldest month first, whatever the input order",
            "2027-01 2027-02",
            () => string.Join(' ', PayrollAnalytics.MonthlyCost([feb, jan])
                .Select(m => m.Period.Key)));
        Expect("Monthly cost: change from the month before", -2_000.00m,
            () => PayrollAnalytics.MonthlyCost([jan, feb])[1].Change);
        Expect("Monthly cost: the first month has no change", null,
            () => PayrollAnalytics.MonthlyCost([jan, feb])[0].Change);
    }

    // Wednesday: exceptions and the Result pattern
    private static void ResultsAndErrors()
    {
        Expect("Success holds its value", 42,
            () => Result<int>.Success(42).Value);
        Expect("Failure holds its error", "test.code False",
            () =>
            {
                Result<int> r = Result<int>.Failure("test.code", "went wrong");
                return $"{r.Error!.Code} {r.IsSuccess}";
            });
        ExpectRefused<InvalidOperationException>("Reading Value of a failure",
            () => _ = Result<int>.Failure("test.code", "went wrong").Value);
        Expect("PayPeriod.Parse: 2027-03", "2027-03",
            () => PayPeriod.Parse("2027-03").Value.Key);
        Expect("PayPeriod.Parse: 2027-13 fails", "period.format",
            () => PayPeriod.Parse("2027-13").Error?.Code);
        Expect("PayPeriod.Parse: March, no number, fails", "period.format",
            () => PayPeriod.Parse("March").Error?.Code);
        Expect("Mapper: a suspended record makes a suspended employee",
            EmploymentStatus.Suspended,
            () => EmployeeMapper.ToDomain(SundayRecord() with
            {
                Status = EmploymentStatus.Suspended,
            }).Value.Status);
        Expect("Mapper: Exited with no exit date fails", "employee.status",
            () => EmployeeMapper.ToDomain(SundayRecord() with
            {
                Status = EmploymentStatus.Exited,
            }).Error?.Code);
        Expect("Mapper: a value the class refuses fails (no crash)",
            "dailyRate is not valid",
            () => EmployeeMapper.ToDomain(SundayRecord() with
            {
                DailyRate = -1m,
            }).Error?.Message);
        Expect("Mapper: exit before hire fails (no crash)", "employee.invalid",
            () => EmployeeMapper.ToDomain(SundayRecord() with
            {
                Status = EmploymentStatus.Exited,
                ExitDate = new DateOnly(2020, 1, 1),
            }).Error?.Code);
    }

    // Friday: polymorphic JSON and CSV
    private static async Task StorageAsync(string temp)
    {
        Expect("ToRecord: a salaried employee becomes a SalariedRecord",
            nameof(SalariedRecord),
            () => EmployeeMapper.ToRecord(Amaka()).GetType().Name);
        Expect("ToRecord keeps status and exit date", "Exited 2027-01-10",
            () =>
            {
                Employee e = Sunday();
                e.RecordExit(new DateOnly(2027, 1, 10));
                EmployeeRecord r = EmployeeMapper.ToRecord(e);
                return $"{r.Status} {r.ExitDate:yyyy-MM-dd}";
            });
        Expect("JSON marks each object with its kind", true,
            () => JsonSerializer.Serialize(EmployeeMapper.ToRecord(Sunday()),
                JsonDefaults.Options).Contains("\"kind\": \"daily\""));

        string json = Path.Combine(temp, "employees.json");
        JsonEmployeeRepository repository = new(json);
        await ExpectAsync("Save then Load: same kinds, same order",
            "Salaried Daily", async () =>
            {
                await repository.SaveAsync([Amaka(), Sunday()]);
                return string.Join(' ', (await repository.LoadAsync()).Employees
                    .Select(e => e.Kind));
            });
        await ExpectAsync("Save then Load: same net pay", 335_935.00m,
            async () => Calc.Calculate((await repository.LoadAsync())
                .Employees[0], Jan).Net);
        string broken = Path.Combine(temp, "broken.json");
        File.WriteAllText(broken, "[\n  { \"kind\": \"daily\",\n    oops\n]");
        await ExpectAsync("Broken JSON: PayrollDataException naming the line",
            "line 3", async () =>
            {
                try
                {
                    await new JsonEmployeeRepository(broken).LoadAsync();
                    return "loaded";
                }
                catch (PayrollDataException ex)
                {
                    return ex.Message[^6..];
                }
            });
        await ExpectRefusedAsync<PayrollDataException>("A missing JSON file",
            () => new JsonEmployeeRepository(Path.Combine(temp, "none.json"))
                .LoadAsync());

        string folder = Path.Combine(temp, "csv");
        Directory.CreateDirectory(folder);
        File.WriteAllLines(Path.Combine(folder, "salaried.csv"),
            [CsvEmployeeSource.SalariedHeader,
             "SF001,Amaka Obi,Finance,Active,2023-03-01,,250000,100000,50000," +
             "20000,1800000,Y"]);
        File.WriteAllLines(Path.Combine(folder, "casual.csv"),
            [CsvEmployeeSource.CasualHeader,
             "CW001,Sunday Okon,Warehouse,Active,2025-11-03,,6500,22,0",
             "SF001,Amaka Obi,Warehouse,Active,2025-11-03,,6500,22,0"]);
        EmployeeBatch batch = await new CsvEmployeeSource(folder).LoadAsync();
        Expect("CSV: department is read", "Finance Warehouse",
            () => string.Join(' ', batch.Employees.Select(e => e.Department)));
        Expect("CSV: a duplicate staff id is rejected",
            "casual.csv line 3: SF001: duplicate staff id (already on salaried.csv " +
            "line 2)", () => batch.Rejected.SingleOrDefault());
        File.WriteAllLines(Path.Combine(folder, "casual.csv"), ["StaffId,Name"]);
        await ExpectRefusedAsync<PayrollDataException>(
            "CSV: a wrong header stops the load",
            () => new CsvEmployeeSource(folder).LoadAsync());
        Expect("Bank file: a comma means quotes", "\"Okafor, Ify\"",
            () => CsvBankFile.Field("Okafor, Ify"));
        Expect("Bank file: quotes are doubled", "\"Ify \"\"Jnr\"\"\"",
            () => CsvBankFile.Field("Ify \"Jnr\""));

        JsonRunHistory history = new(Path.Combine(temp, "history"));
        await ExpectAsync("History: a saved run loads back", "2027-01 335,935.00",
            async () =>
            {
                await history.SaveAsync(new RunSummary(Jan,
                    [Calc.Calculate(Amaka(), Jan).ToLine()]));
                RunSummary run = (await history.LoadAllAsync()).Single();
                return $"{run.Period.Key} {run.Payslips[0].Net:N2}";
            });

        await ExpectAsync("A JSON round trip keeps a suspended status (Week 4)",
            EmploymentStatus.Suspended, async () =>
            {
                Employee e = Sunday();
                e.Suspend();
                await repository.SaveAsync([e]);
                return (await repository.LoadAsync()).Employees[0].Status;
            });
    }

    // Runs one check. try/catch turns a crash into a FAIL line.
    private static void Expect(string name, object? expected, Func<object?> check)
    {
        object? actual;
        try
        {
            actual = check();
        }
        catch (Exception ex)
        {
            Fail($"{name}: crashed with {ex.GetType().Name}: " +
                ex.Message.Split('\n')[0]);
            return;
        }
        if (Equals(expected, actual))
        {
            Pass(name);
            return;
        }
        Fail($"{name}: expected {expected ?? "null"}, got {actual ?? "null"}");
    }

    // The same for code that awaits something
    private static async Task ExpectAsync<T>(string name, T expected,
        Func<Task<T>> check)
    {
        T actual;
        try
        {
            actual = await check();
        }
        catch (Exception ex)
        {
            Fail($"{name}: crashed with {ex.GetType().Name}: " +
                ex.Message.Split('\n')[0]);
            return;
        }
        if (Equals(expected, actual))
        {
            Pass(name);
            return;
        }
        Fail($"{name}: expected {expected?.ToString() ?? "null"}, " +
            $"got {actual?.ToString() ?? "null"}");
    }

    private static async Task ExpectRefusedAsync<T>(string name,
        Func<Task> action)
        where T : Exception
    {
        try
        {
            await action();
        }
        catch (T)
        {
            Pass(name);
            return;
        }
        catch (Exception ex)
        {
            Fail($"{name}: refused with {ex.GetType().Name}, not {typeof(T).Name}");
            return;
        }
        Fail($"{name}: was allowed");
    }

    // Passes only if the action is refused with exception type T.
    private static void ExpectRefused<T>(string name, Action action)
        where T : Exception
    {
        try
        {
            action();
        }
        catch (T)
        {
            Pass(name);
            return;
        }
        catch (Exception ex)
        {
            Fail($"{name}: refused with {ex.GetType().Name}, not {typeof(T).Name}");
            return;
        }
        Fail($"{name}: was allowed");
    }

    private static void Pass(string name)
    {
        _passed++;
        Console.WriteLine($"PASS  {name}");
    }

    private static void Fail(string message)
    {
        _failed++;
        Console.WriteLine($"FAIL  {message}");
    }

    private static Employee Amaka() => new SalariedEmployee("SF001", "Amaka Obi",
        "Finance", new DateOnly(2023, 3, 1), 1_800_000m, 250_000m, 100_000m,
        50_000m, 20_000m, true);

    private static Employee Sunday() => new DailyPaidEmployee("CW001",
        "Sunday Okon", "Warehouse", new DateOnly(2025, 11, 3), 0m, 6_500m, 22);

    private static DailyPaidRecord SundayRecord() => new("CW001", "Sunday Okon",
        "Warehouse", EmploymentStatus.Active, new DateOnly(2025, 11, 3), null, 0m,
        6_500m, 22);

    // A payslip line with just the figures the analytics use.
    private static PayslipLine Line(string id, string department, decimal gross,
        decimal paye, decimal net, decimal employerPension) =>
        new(id, "Test " + id, department, "Test", 31, gross, 0m, 0m, paye, net,
            employerPension);
}
