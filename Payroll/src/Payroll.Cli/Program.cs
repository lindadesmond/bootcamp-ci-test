// Payroll - Week 15 Track A lab (reference)
// Files (Week 4):
//   dotnet run -- run samples/2027-01 2027-01   pay January from the CSV files
//   dotnet run -- convert samples/2027-03 employees.json
//   dotnet run -- report                        compare every saved month
// Database (Week 6; first: dotnet ef database update):
//   dotnet run -- db import samples/2027-01 2027-01   CSV month -> database
//   dotnet run -- db run 2027-01                      pay it, save the run
//   dotnet run -- db report                           the report, from SQL
//   dotnet run -- db compare 2027-03     C# and usp_RunMonthlyPayroll agree?
//   dotnet run -- db emails samples/emails.csv   where payslips go (Week 13)
// Accounts (Week 11; first: dotnet ef database update --context
// AccountsDbContext). The password is typed, never put on the command line:
//   dotnet run -- users add amina.hr HR
//   dotnet run -- users add amaka.self Employee SF001
//   dotnet run -- users list
//   dotnet run -- users unlock amina.hr     after five wrong passwords
//   dotnet run -- users remove amaka.self
// The web app (Week 7) is src/Payroll.Web: the same AddPayroll, over HTTP.
using System.Globalization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Payroll.Cli;
using Payroll.Domain;
using Payroll.Hosting;
using Payroll.Storage;

CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-NG");

// The generic host: configuration (appsettings.json, your secrets,
// environment variables), logging and the container. Args = [] because our
// arguments are commands, not settings.
HostApplicationBuilder builder = Host.CreateApplicationBuilder(
    new HostApplicationBuilderSettings
    {
        Args = [],
        ContentRootPath = AppContext.BaseDirectory,
    });
// A tool on your own computer always reads your secrets; environment
// variables are added again so that a server's values still win.
builder.Configuration.AddUserSecrets<Program>(optional: true);
builder.Configuration.AddEnvironmentVariables();
builder.Services.AddPayroll(builder.Configuration);

using IHost host = builder.Build();
try
{
    // Starting the host checks the options (ValidateOnStart)
    await host.StartAsync();
    PayrollOptions options = host.Services
        .GetRequiredService<IOptions<PayrollOptions>>().Value;
    int exitCode = args switch
    {
        ["run", string source, string month] =>
            await RunAsync(host.Services, options, source, month),
        ["convert", string folder, string json] =>
            await ConvertAsync(folder, json),
        ["report"] => await ReportAsync(options),
        ["db", "migrate"] => await DbMigrateAsync(host.Services),
        ["db", "import", string folder, string month] =>
            await DbImportAsync(host.Services, folder, month),
        ["db", "run", string month] =>
            await DbRunAsync(host.Services, options, month),
        ["db", "report"] => await DbReportAsync(host.Services),
        ["db", "compare", string month] =>
            await DbCompareAsync(host.Services, month),
        ["db", "emails", string file] =>
            await DbEmailsAsync(host.Services, file),
        ["users", "add", string userName, string role] =>
            await UsersAddAsync(host.Services, userName, role, null),
        ["users", "add", string userName, string role, string staffId] =>
            await UsersAddAsync(host.Services, userName, role, staffId),
        ["users", "list"] => await UsersListAsync(host.Services),
        ["users", "unlock", string userName] => await UsersChangeAsync(
            host.Services, "Unlocked", s => s.UnlockAsync(userName)),
        ["users", "remove", string userName] => await UsersChangeAsync(
            host.Services, "Removed", s => s.RemoveAsync(userName)),
        _ => Usage(),
    };
    await host.StopAsync();
    return exitCode;
}
catch (OptionsValidationException ex)
{
    // A setting is missing or wrong: say which, before any work is done
    foreach (string failure in ex.Failures)
    {
        Console.WriteLine($"Setting refused: {failure}");
    }
    return 2;
}
catch (PayrollDataException ex)
{
    // Expected trouble with a whole file or the database: say which, and
    // stop. Any other exception is a bug, so it is not caught.
    Console.WriteLine($"Cannot use {ex.Message}");
    return 3;
}

static async Task<int> RunAsync(IServiceProvider services,
    PayrollOptions options, string source, string month)
{
    Result<PayPeriod> period = PayPeriod.Parse(month);
    if (!period.IsSuccess)
    {
        Console.WriteLine(period.Error!.Message);
        return 2;
    }
    bool isJson = source.EndsWith(".json", StringComparison.OrdinalIgnoreCase);
    IEmployeeSource employees = isJson
        ? new JsonEmployeeRepository(source)
        : new CsvEmployeeSource(source);
    PayrollRun run = new(employees,
        services.GetRequiredService<PayrollCalculator>(), new ConsoleReport());
    PayrollResult result = await run.RunAsync(period.Value);
    await new JsonRunHistory(options.HistoryFolder)
        .SaveAsync(result.ToSummary());
    await SaveBankFileAsync(options, result);
    return result.Rejected.Count == 0 ? 0 : 1;
}

static async Task SaveBankFileAsync(PayrollOptions options,
    PayrollResult result)
{
    string bankFile = await new CsvBankFile(options.HistoryFolder)
        .WriteAsync(result.ToSummary());
    Console.WriteLine();
    Console.WriteLine($"Saved the run and {bankFile}");
}

static async Task<int> ConvertAsync(string folder, string json)
{
    EmployeeBatch batch = await new CsvEmployeeSource(folder).LoadAsync();
    await new JsonEmployeeRepository(json).SaveAsync(batch.Employees);
    Console.WriteLine($"Wrote {batch.Employees.Count} employees to {json}");
    foreach (string row in batch.Rejected)
    {
        Console.WriteLine($"  rejected: {row}");
    }
    return batch.Rejected.Count == 0 ? 0 : 1;
}

static async Task<int> ReportAsync(PayrollOptions options)
{
    List<RunSummary> runs = await new JsonRunHistory(options.HistoryFolder)
        .LoadAllAsync();
    AnalyticsReport.Write(runs);
    return 0;
}

// Week 15: "dotnet ef database update" for both contexts, without the SDK
static async Task<int> DbMigrateAsync(IServiceProvider services)
{
    await using AsyncServiceScope scope = services.CreateAsyncScope();
    await scope.ServiceProvider.GetRequiredService<IStoreSetup>()
        .UpdateAsync();
    Console.WriteLine("The database is up to date");
    return 0;
}

static async Task<int> DbImportAsync(IServiceProvider services, string folder,
    string month)
{
    Result<PayPeriod> period = PayPeriod.Parse(month);
    if (!period.IsSuccess)
    {
        Console.WriteLine(period.Error!.Message);
        return 2;
    }
    EmployeeBatch batch = await new CsvEmployeeSource(folder).LoadAsync();
    // A scope per command, as a web request has one: its DbContext is
    // disposed at the end
    await using AsyncServiceScope scope = services.CreateAsyncScope();
    ImportSummary done = await scope.ServiceProvider
        .GetRequiredService<PayrollService>().ImportAsync(batch, period.Value);
    Console.WriteLine($"Imported {period.Value}: {done.NewEmployees} new " +
        $"and {done.UpdatedEmployees} updated employees");
    Console.WriteLine($"  status changes {done.StatusChanges}, pay changes " +
        $"{done.PayChanges}, timesheets {done.Timesheets}");
    foreach (string row in done.Rejected)
    {
        Console.WriteLine($"  rejected: {row}");
    }
    return done.Rejected.Count == 0 ? 0 : 1;
}

static async Task<int> DbRunAsync(IServiceProvider services,
    PayrollOptions options, string month)
{
    Result<PayPeriod> period = PayPeriod.Parse(month);
    if (!period.IsSuccess)
    {
        Console.WriteLine(period.Error!.Message);
        return 2;
    }
    await using AsyncServiceScope scope = services.CreateAsyncScope();
    Result<PayrollResult> paid = await scope.ServiceProvider
        .GetRequiredService<PayrollService>()
        .PayAsync(period.Value, new ConsoleReport());
    if (!paid.IsSuccess)
    {
        Console.WriteLine(paid.Error!.Message);
        return 1;
    }
    await SaveBankFileAsync(options, paid.Value);
    return paid.Value.Rejected.Count == 0 ? 0 : 1;
}

static async Task<int> DbReportAsync(IServiceProvider services)
{
    await using AsyncServiceScope scope = services.CreateAsyncScope();
    AnalyticsReport.Write(await scope.ServiceProvider
        .GetRequiredService<PayrollService>().HistoryAsync());
    return 0;
}

static async Task<int> DbCompareAsync(IServiceProvider services, string month)
{
    Result<PayPeriod> period = PayPeriod.Parse(month);
    if (!period.IsSuccess)
    {
        Console.WriteLine(period.Error!.Message);
        return 2;
    }
    await using AsyncServiceScope scope = services.CreateAsyncScope();
    Comparison comparison = await scope.ServiceProvider
        .GetRequiredService<PayrollService>().CompareAsync(period.Value);
    foreach (string difference in comparison.Differences)
    {
        Console.WriteLine(difference);
    }
    Console.WriteLine(comparison.Agree
        ? $"{period.Value}: the C# calculator and usp_RunMonthlyPayroll " +
          $"agree on all {comparison.Payslips} payslips, to the kobo"
        : $"{period.Value}: {comparison.Differences.Count} differences");
    return comparison.Agree ? 0 : 1;
}

// StaffId,Email - one person a line. Only the address changes; people who
// have left stay as they are.
static async Task<int> DbEmailsAsync(IServiceProvider services, string file)
{
    await using AsyncServiceScope scope = services.CreateAsyncScope();
    EmployeeService employees = scope.ServiceProvider
        .GetRequiredService<EmployeeService>();
    int saved = 0;
    int refused = 0;
    foreach (string line in (await File.ReadAllLinesAsync(file)).Skip(1))
    {
        string[] fields = line.Split(',');
        Result<EmployeeProfile> person = await employees.FindAsync(fields[0]);
        if (person.IsSuccess)
        {
            person = await employees.UpdateAsync(fields[0], new(
                person.Value.Name, person.Value.Department,
                person.Value.AnnualRent, fields.ElementAtOrDefault(1)));
        }
        if (person.IsSuccess)
        {
            saved++;
        }
        else
        {
            refused++;
            Console.WriteLine($"  {fields[0]}: {person.Error!.Message}");
        }
    }
    Console.WriteLine($"Saved {saved} e-mail addresses, {refused} refused");
    return refused == 0 ? 0 : 1;
}

static async Task<int> UsersAddAsync(IServiceProvider services,
    string userName, string role, string? staffId)
{
    string? password = ReadPassword();
    if (string.IsNullOrEmpty(password))
    {
        Console.WriteLine("No password given");
        return 2;
    }
    await using AsyncServiceScope scope = services.CreateAsyncScope();
    Result<Account> added = await scope.ServiceProvider
        .GetRequiredService<AccountService>()
        .AddAsync(userName, password, role, staffId);
    if (!added.IsSuccess)
    {
        Console.WriteLine($"Not added: {added.Error!.Message}");
        return 1;
    }
    Console.WriteLine($"Added {added.Value.UserName} ({role}" +
        (staffId is null ? ")" : $", {staffId})"));
    return 0;
}

// Typed at the keyboard, the password is not shown. Piped in (a script,
// the checks), it is the first line of the input. Never an argument: those
// stay in the shell's history and in the list of running programs.
static string? ReadPassword()
{
    if (Console.IsInputRedirected)
    {
        return Console.ReadLine();
    }
    Console.Write("Password: ");
    System.Text.StringBuilder typed = new();
    for (ConsoleKeyInfo key = Console.ReadKey(intercept: true);
        key.Key != ConsoleKey.Enter; key = Console.ReadKey(intercept: true))
    {
        if (key.Key == ConsoleKey.Backspace && typed.Length > 0)
        {
            typed.Length--;
        }
        else if (!char.IsControl(key.KeyChar))
        {
            typed.Append(key.KeyChar);
        }
    }
    Console.WriteLine();
    return typed.ToString();
}

static async Task<int> UsersListAsync(IServiceProvider services)
{
    await using AsyncServiceScope scope = services.CreateAsyncScope();
    foreach (Account account in await scope.ServiceProvider
        .GetRequiredService<AccountService>().ListAsync())
    {
        Console.WriteLine($"{account.UserName,-20} " +
            $"{string.Join(", ", account.Roles),-10} {account.StaffId}");
    }
    return 0;
}

static async Task<int> UsersChangeAsync(IServiceProvider services,
    string done, Func<AccountService, Task<Result<Account>>> change)
{
    await using AsyncServiceScope scope = services.CreateAsyncScope();
    Result<Account> changed = await change(scope.ServiceProvider
        .GetRequiredService<AccountService>());
    Console.WriteLine(changed.IsSuccess
        ? $"{done} {changed.Value.UserName}"
        : changed.Error!.Message);
    return changed.IsSuccess ? 0 : 1;
}

static int Usage()
{
    Console.WriteLine(
        "Usage: dotnet run -- run <csv folder | file.json> <yyyy-MM>");
    Console.WriteLine("       dotnet run -- convert <csv folder> <file.json>");
    Console.WriteLine("       dotnet run -- report");
    Console.WriteLine("       dotnet run -- db migrate");
    Console.WriteLine("       dotnet run -- db import <csv folder> <yyyy-MM>");
    Console.WriteLine("       dotnet run -- db run <yyyy-MM>");
    Console.WriteLine("       dotnet run -- db report");
    Console.WriteLine("       dotnet run -- db compare <yyyy-MM>");
    Console.WriteLine("       dotnet run -- db emails <file.csv>");
    Console.WriteLine("       dotnet run -- users add <name> <HR|Payroll|" +
        "Employee> [staff id]");
    Console.WriteLine("       dotnet run -- users list");
    Console.WriteLine("       dotnet run -- users unlock <name>");
    Console.WriteLine("       dotnet run -- users remove <name>");
    return 2;
}
