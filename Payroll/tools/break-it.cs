// Do your unit tests notice a mistake? This program makes a COPY of the
// payroll, breaks one line, runs your tests, repairs it, breaks the next...
//   dotnet run tools/break-it.cs          all of them (about two minutes)
//   dotnet run tools/break-it.cs 5        only those of TODO 5
// "caught":   a test went red. Good!
// "SURVIVED": the payroll was wrong and every test stayed green.
// Your own files are never changed.
using System.Diagnostics;

const string Domain = "src/Payroll.Domain/";
const string Hosting = "src/Payroll.Hosting/";

Break[] breaks =
[
    new(1, "21% becomes 20%", Domain + "NigeriaTaxRules2025.cs",
        "0.18m, 0.21m", "0.18m, 0.20m"),
    new(1, "exactly the minimum wage pays tax",
        Domain + "NigeriaTaxRules2025.cs",
        "contractMonthlyPay <= MinimumWage",
        "contractMonthlyPay < MinimumWage"),
    new(1, "rent relief has no limit", Domain + "NigeriaTaxRules2025.cs",
        "Math.Min(annualRent * RentReliefRate, RentReliefCap)",
        "annualRent * RentReliefRate"),
    new(2, "2025 is allowed", Domain + "PayPeriod.cs",
        "|| year < FirstYear ||", "|| year < FirstYear - 1 ||"),
    new(2, "month 0 is allowed", Domain + "PayPeriod.cs",
        "month < 1 ||", "month < 0 ||"),
    new(3, "the last day is not counted", Domain + "Employee.cs",
        "- from.DayNumber + 1", "- from.DayNumber"),
    new(3, "hired on the last day: not paid", Domain + "Employee.cs",
        "HireDate > period.End", "HireDate >= period.End"),
    new(3, "left on the first day: not paid", Domain + "Employee.cs",
        "ExitDate < period.Start", "ExitDate <= period.Start"),
    new(4, "suspended people get a payslip", Domain + "PayrollRun.cs",
        "                continue;\n", ""),
    new(4, "the report is forgotten", Domain + "PayrollRun.cs",
        "        _report.Write(result);\n", ""),
    new(5, "a month can be paid twice", Hosting + "PayrollService.cs",
        "if (await _runs.IsPaidAsync(period))",
        "if (await _runs.IsPaidAsync(period) && period.Days == 0)"),
    new(5, "the run is not saved", Hosting + "PayrollService.cs",
        "        await _runs.SaveAsync(result.ToSummary());\n", ""),
    new(6, "somebody joins on the last paid day",
        Hosting + "EmployeeService.cs",
        "employee.HireDate <= paid", "employee.HireDate < paid"),
    new(6, "a staff id is used twice", Hosting + "EmployeeService.cs",
        "if (await _registry.ExistsAsync(employee.StaffId))",
        "if (await _registry.ExistsAsync(employee.StaffId + \"?\"))"),
];

string root = Directory.GetCurrentDirectory();
if (!File.Exists(Path.Combine(root, "Payroll.slnx")))
{
    Console.WriteLine("Run this in the Payroll folder (with Payroll.slnx)");
    return 2;
}
if (args is [string number])
{
    breaks = [.. breaks.Where(b => b.Todo.ToString() == number)];
}

string copy = Path.Combine(Path.GetTempPath(),
    "break-it-" + Guid.NewGuid().ToString("N")[..8]);
try
{
    CopyTree(root, copy);
    if (!await GreenAsync(copy))
    {
        Console.WriteLine("Your tests must be green before we break " +
            "anything: dotnet test --project tests/Payroll.UnitTests");
        return 1;
    }
    int caught = 0;
    foreach (Break b in breaks)
    {
        string file = Path.Combine(copy, b.File);
        string good = (await File.ReadAllTextAsync(file)).ReplaceLineEndings("\n");
        if (!good.Contains(b.Good))
        {
            Console.WriteLine($"?         TODO {b.Todo}  {b.Name}: this " +
                "line is not in your code any more");
            continue;
        }
        await File.WriteAllTextAsync(file, good.Replace(b.Good, b.Bad));
        bool survived = await GreenAsync(copy);
        await File.WriteAllTextAsync(file, good);
        caught += survived ? 0 : 1;
        Console.WriteLine($"{(survived ? "SURVIVED" : "caught  ")}  " +
            $"TODO {b.Todo}  {b.Name}");
    }
    Console.WriteLine();
    Console.WriteLine($"caught {caught} of {breaks.Length}");
    return caught == breaks.Length ? 0 : 1;
}
finally
{
    if (Directory.Exists(copy))
    {
        Directory.Delete(copy, recursive: true);
    }
}

// Builds and runs the unit tests of that copy; true: all green
static async Task<bool> GreenAsync(string folder)
{
    ProcessStartInfo start = new("dotnet",
        ["run", "--project", "tests/Payroll.UnitTests"])
    {
        WorkingDirectory = folder,
        RedirectStandardOutput = true,
        RedirectStandardError = true,
    };
    using Process process = Process.Start(start)!;
    Task<string> output = process.StandardOutput.ReadToEndAsync();
    Task<string> errors = process.StandardError.ReadToEndAsync();
    await process.WaitForExitAsync();
    if ((await output + await errors).Contains("error CS"))
    {
        throw new InvalidOperationException("the copy does not compile: " +
            await output);
    }
    return process.ExitCode == 0;
}

// The source, not the build output, and only what the unit tests need
static void CopyTree(string from, string to)
{
    foreach (string file in Directory.EnumerateFiles(from, "*",
        SearchOption.AllDirectories))
    {
        string name = Path.GetRelativePath(from, file).Replace('\\', '/');
        if (name.Split('/').Any(p => p is "bin" or ".git" or ".vs")
            || !(name.StartsWith("src/") || name.StartsWith("tests/")
                || name == "global.json"))
        {
            continue;
        }
        string target = Path.Combine(to, name);
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        File.Copy(file, target);
    }
}

record Break(int Todo, string Name, string File, string Good, string Bad);
