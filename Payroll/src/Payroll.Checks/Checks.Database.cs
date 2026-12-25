using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.Configuration;
using Payroll.Data;
using Payroll.Domain;
using Payroll.Storage;

namespace Payroll.Checks;

// Known answers for Payroll.Data. They build a database of their own,
// SahelPayrollChecks, on the server in your connection string, and delete it
// at the end - your SahelPayroll database is never touched.
public static partial class Checks
{
    private static readonly PayPeriod Mar = new(2027, 3);
    private static readonly PayPeriod Apr = new(2027, 4);
    private static readonly CommandCounter Commands = new();
    private static DbContextOptions<PayrollDbContext>? _options;

    // A new, short-lived DbContext for each piece of work
    private static PayrollDbContext NewDb() => new(_options!);

    private static async Task DatabaseAsync()
    {
        string? connectionString = ChecksConnectionString();
        if (connectionString is null)
        {
            Fail("Database: ConnectionStrings:Payroll is not set (see README)");
            return;
        }
        _options = PayrollDbContext.Options(connectionString, Commands);

        Section("Monday: the model (DbContext and Fluent API)");
        Model();
        Section("Wednesday: migrations and seeding");
        bool built = await BuildAsync();
        if (!built)
        {
            return;
        }
        try
        {
            await MigrationsAsync();
            await ImportAsync();
            Section("Monday: the database says no");
            await RefusalsAsync();
            Section("Friday: LINQ and stored procedures");
            await QueriesAsync();
            await ProcedureAsync();
            await Week7Async(connectionString);
            await Week9Async(connectionString);
            await Week10Async(connectionString);
            await Week11Async(connectionString);
            await Week12Async(connectionString);
            await Week13Async(connectionString);
            await Week14Async(connectionString);
        }
        finally
        {
            await using PayrollDbContext db = NewDb();
            await db.Database.EnsureDeletedAsync();
        }
    }

    private static void Model()
    {
        using PayrollDbContext db = NewDb();
        // The design-time model: everything the configurations said, including
        // check constraints and seed data (only migrations need those)
        IModel model = db.GetService<IDesignTimeModel>().Model;
        IEntityType employee = model.FindEntityType(typeof(EmployeeEntity))!;
        IEntityType payslip = model.FindEntityType(typeof(PayslipEntity))!;
        IEntityType salary = model.FindEntityType(typeof(SalaryEntity))!;
        IEntityType timesheet = model.FindEntityType(typeof(TimesheetEntity))!;

        Expect("Twelve tables (the view is not one)", 12,
            () => model.GetEntityTypes()
                .Count(e => e.GetTableName() is not null));
        Expect("Employees: (StaffId, Kind) is an alternate key",
            "UQ_Employees_StaffId_Kind",
            () => employee.GetKeys().Single(k => !k.IsPrimaryKey()).GetName());
        Expect("Payslips: the key is PayRunId and StaffId", "PayRunId StaffId",
            () => Names(payslip.FindPrimaryKey()!.Properties));
        Expect("Payslips: Net is worked out and stored by SQL Server", true,
            () => payslip.FindProperty("Net") is { } net
                && net.GetComputedColumnSql() is not null
                && net.GetIsStored() == true);
        Expect("Payslips: foreign keys named as in Week 5",
            "FK_Payslips_Departments FK_Payslips_Employees FK_Payslips_PayRuns",
            () => string.Join(' ', payslip.GetForeignKeys()
                .Select(f => f.GetConstraintName()).Order()));
        Expect("Payslips: deleting a pay run never deletes its payslips",
            DeleteBehavior.Restrict,
            () => payslip.GetForeignKeys()
                .Single(f => f.PrincipalEntityType == model.FindEntityType(
                    typeof(PayRunEntity))).DeleteBehavior);
        Expect("SalaryHistory points at Employees (StaffId, Kind)",
            "StaffId Kind",
            () => Names(salary.GetForeignKeys().Single().Properties));
        Expect("Money is DECIMAL(12, 2)", "decimal(12,2)",
            () => payslip.FindProperty("Gross")!.GetColumnType());
        Expect("Names are Unicode, staff ids are not",
            "nvarchar(100) varchar(10)",
            () => employee.FindProperty("Name")!.GetColumnType() + " "
                + employee.FindProperty("StaffId")!.GetColumnType());
        Expect("Timesheets: the 1st, no more days than the month has",
            "CK_Timesheets_DaysInMonth CK_Timesheets_FirstOfMonth",
            () => string.Join(' ', timesheet.GetCheckConstraints()
                .Select(c => c.Name).Where(n => n != "CK_Timesheets_Kind")
                .Order()));
        Expect("Tax bands are seed data: six, the top one open-ended", "6 True",
            () =>
            {
                var bands = model.FindEntityType(typeof(TaxBandEntity))!
                    .GetSeedData().ToList();
                bool open = bands.Count > 0 && bands[^1]["ToAmount"] is null;
                return $"{bands.Count} {open}";
            });
    }

    // The checks' own database, made by your migrations
    private static async Task<bool> BuildAsync()
    {
        try
        {
            await using PayrollDbContext db = NewDb();
            await db.Database.EnsureDeletedAsync();
            await db.Database.MigrateAsync();
            Pass("The migrations build the database");
            return true;
        }
        catch (Exception ex)
        {
            Fail($"The migrations build the database: {ex.GetType().Name}: " +
                $"{FirstLine(ex.Message)}");
            return false;
        }
    }

    private static async Task MigrationsAsync()
    {
        await using PayrollDbContext db = NewDb();
        Expect("No model changes are waiting for a migration", false,
            () => db.Database.HasPendingModelChanges());
        // A migration's id is its time stamp, _, then its name
        await ExpectAsync("Migrations applied",
            "InitialCreate AddPayrollProcedure AddDocumentsAndEmail", async () =>
                string.Join(' ', (await db.Database.GetAppliedMigrationsAsync())
                    .Select(m => m[(m.IndexOf('_') + 1)..])));
        await ExpectAsync("Seed data: 5 departments, 6 tax bands, 1 rule set",
            "5 6 1", async () => $"{await db.Departments.CountAsync()} " +
                $"{await db.TaxBands.CountAsync()} " +
                $"{await db.PayrollRules.CountAsync()}");
        await ExpectAsync("The procedure and Week 5's five views exist", 6,
            async () => await db.Database.SqlQuery<int>($"""
                SELECT COUNT(*) AS Value FROM sys.objects
                WHERE name = 'usp_RunMonthlyPayroll' OR name LIKE 'vw[_]%'
                """).SingleAsync());
    }

    // Wednesday: Week 4's CSV months into the database
    private static async Task ImportAsync()
    {
        string samples = SamplesFolder();
        ImportSummary jan = await ImportMonthAsync(samples, Jan);
        Expect("Import January: 18 new employees", 18, () => jan.NewEmployees);
        Expect("Import January: 3 status changes (1 on leave, 2 suspended)", 3,
            () => jan.StatusChanges);
        await ExpectAsync("Import January again: nothing changes", "0 0 0 0 0",
            async () =>
            {
                ImportSummary again = await ImportMonthAsync(samples, Jan);
                return $"{again.NewEmployees} {again.UpdatedEmployees} " +
                    $"{again.StatusChanges} {again.PayChanges} " +
                    $"{again.Timesheets}";
            });
        await ImportMonthAsync(samples, Feb);
        await ExpectAsync("Import February: SF004 on leave, then back at work",
            "2027-01-01 OnLeave, 2027-02-01 Active", async () =>
            {
                await using PayrollDbContext db = NewDb();
                return string.Join(", ", await db.StatusChanges
                    .Where(s => s.StaffId == "SF004")
                    .OrderBy(s => s.EffectiveFrom)
                    .Select(s => s.EffectiveFrom.ToString("yyyy-MM-dd") + " "
                        + s.Status)
                    .ToListAsync());
            });
        ImportSummary mar = await ImportMonthAsync(samples, Mar);
        await ExpectAsync("Import March: Kunle's raise is a new row",
            "2024-08-19 95000.00, 2027-03-01 110000.00", async () =>
            {
                await using PayrollDbContext db = NewDb();
                List<SalaryEntity> rows = await db.Salaries
                    .Where(s => s.StaffId == "SF010")
                    .OrderBy(s => s.EffectiveFrom).ToListAsync();
                return string.Join(", ", rows.Select(r =>
                    $"{r.EffectiveFrom:yyyy-MM-dd} {r.Basic.ToString("0.00",
                        System.Globalization.CultureInfo.InvariantCulture)}"));
            });
        Expect("Import March: 2 people updated (two exit dates)", 2,
            () => mar.UpdatedEmployees);
        await ExpectAsync("Changing an employee's kind is rejected",
            "CW001: is Daily in the database, Salaried in the file", async () =>
            {
                Employee wrong = new SalariedEmployee("CW001", "Sunday Okon",
                    "Warehouse", new DateOnly(2025, 11, 3), 0m, 1m, 0m, 0m, 0m,
                    false);
                await using PayrollDbContext db = NewDb();
                ImportSummary s = await new PayrollImporter(db)
                    .ImportAsync(new EmployeeBatch([wrong], []), Mar);
                return s.Rejected.SingleOrDefault();
            });
    }

    private static async Task RefusalsAsync()
    {
        await ExpectAsync("A staff id that is not two letters + three digits",
            547, () => RefusedAsync(db => db.Employees.Add(new EmployeeEntity
            {
                StaffId = "S-01",
                Name = "Test",
                DepartmentId = 1,
                Kind = "Daily",
                HireDate = new DateOnly(2027, 1, 1),
            })));
        await ExpectAsync("A salary for a casual worker", 547,
            () => RefusedAsync(db => db.Salaries.Add(new SalaryEntity
            {
                StaffId = "CW001",
                EffectiveFrom = new DateOnly(2027, 4, 1),
                Basic = 100_000m,
            })));
        await ExpectAsync("A 32-day timesheet", 547,
            () => RefusedAsync(db => db.Timesheets.Add(new TimesheetEntity
            {
                StaffId = "CW001",
                PeriodStart = new DateOnly(2027, 5, 1),
                DaysWorked = 32,
            })));
        await ExpectAsync("A timesheet for the 15th, not the 1st", 547,
            () => RefusedAsync(db => db.Timesheets.Add(new TimesheetEntity
            {
                StaffId = "CW001",
                PeriodStart = new DateOnly(2027, 5, 15),
                DaysWorked = 10,
            })));
    }

    private static async Task QueriesAsync()
    {
        await ExpectAsync("DbEmployeeSource, January: 16 employed, 0 rejected",
            "16 0", async () =>
            {
                await using PayrollDbContext db = NewDb();
                EmployeeBatch b = await new DbEmployeeSource(db, Jan)
                    .LoadAsync();
                return $"{b.Employees.Count} {b.Rejected.Count}";
            });
        await ExpectAsync("DbEmployeeSource: Kunle's basic in February, March",
            "95000 110000", async () =>
            {
                await using PayrollDbContext db = NewDb();
                decimal feb = await BasicAsync(db, Feb, "SF010");
                decimal mar = await BasicAsync(db, Mar, "SF010");
                return $"{feb:0} {mar:0}";
            });
        await ExpectAsync("DbEmployeeSource sends ONE query (no N+1)", 1,
            async () =>
            {
                await using PayrollDbContext db = NewDb();
                Commands.Count = 0;
                await new DbEmployeeSource(db, Mar).LoadAsync();
                return Commands.Count;
            });
        await ExpectAsync("DbEmployeeSource only reads: nothing is tracked", 0,
            async () =>
            {
                await using PayrollDbContext db = NewDb();
                await new DbEmployeeSource(db, Mar).LoadAsync();
                return db.ChangeTracker.Entries().Count();
            });

        foreach ((PayPeriod period, decimal net) in new[]
        {
            (Jan, 9_034_981.41m), (Feb, 9_595_027.30m), (Mar, 9_136_895.08m),
        })
        {
            await ExpectAsync($"Pay {period} from the database: net pay", net,
                async () => (await PayAndSaveAsync(period)).Totals.Net);
        }
        await ExpectRefusedAsync<PayrollDataException>(
            "Saving a month that is already paid",
            async () =>
            {
                await using PayrollDbContext db = NewDb();
                await new DbRunHistory(db).SaveAsync(new RunSummary(Jan, []));
            });
        await ExpectAsync("Run history: 3 months, 16 payslips in March", "3 16",
            async () =>
            {
                await using PayrollDbContext db = NewDb();
                List<RunSummary> runs = await new DbRunHistory(db)
                    .LoadAllAsync();
                return $"{runs.Count} {runs.LastOrDefault()?.Payslips.Count}";
            });
        await ExpectAsync("Run history comes back in one query", 1, async () =>
        {
            await using PayrollDbContext db = NewDb();
            Commands.Count = 0;
            await new DbRunHistory(db).LoadAllAsync();
            return Commands.Count;
        });
        await ExpectAsync("vw_PayRunTotals via EF Core: March employer cost",
            13_048_325.82m, async () =>
            {
                await using PayrollDbContext db = NewDb();
                var totals = await new DbRunHistory(db).TotalsAsync();
                return totals[^1].EmployerCost;
            });
    }

    private static async Task ProcedureAsync()
    {
        await ExpectAsync("usp_RunMonthlyPayroll agrees with C#: March", 0,
            async () =>
            {
                await using PayrollDbContext db = NewDb();
                PayrollRun run = new(new DbEmployeeSource(db, Mar), Calc,
                    new NoReport());
                List<PayslipLine> csharp = (await run.RunAsync(Mar)).ToSummary()
                    .Payslips;
                List<PayslipLine> sql = await new StoredProcedurePayroll(db)
                    .TryMonthAsync(Mar);
                return PayslipComparison.Differences(csharp, sql).Count
                    + (sql.Count == 16 ? 0 : 100);
            });
        await ExpectAsync("Trying a month leaves the database as it was",
            "3 45 3", async () =>
            {
                await using PayrollDbContext db = NewDb();
                await new StoredProcedurePayroll(db).TryMonthAsync(Mar);
                int marchRun = await db.PayRuns
                    .Where(r => r.PeriodStart == Mar.Start)
                    .Select(r => r.PayRunId).SingleAsync();
                return $"{await db.PayRuns.CountAsync()} " +
                    $"{await db.Payslips.CountAsync()} {marchRun}";
            });
        await ExpectRefusedAsync<PayrollDataException>(
            "A month the procedure refuses (no April timesheets)",
            async () =>
            {
                await using PayrollDbContext db = NewDb();
                await new StoredProcedurePayroll(db).TryMonthAsync(Apr);
            });
        await ExpectAsync("FromSql sends {value} as a parameter, not SQL",
            0, async () =>
            {
                string attack = "x' OR '1'='1";
                await using PayrollDbContext db = NewDb();
                return await db.Employees
                    .FromSql(
                        $"SELECT * FROM dbo.Employees WHERE StaffId = {attack}")
                    .CountAsync();
            });

        // Week 6: the check of our own (MyCheck)
        await ExpectAsync("MyCheck: SF014 (hired in March): no February pay",
            0, async () =>
            {
                await using PayrollDbContext db = NewDb();
                return await db.Payslips.CountAsync(p => p.StaffId == "SF014"
                    && p.PayRun.PeriodStart == Feb.Start);
            });
    }

    // ------------------------------------------------------------ helpers

    private static async Task<ImportSummary> ImportMonthAsync(string samples,
        PayPeriod period)
    {
        EmployeeBatch batch = await new CsvEmployeeSource(
            Path.Combine(samples, period.Key)).LoadAsync();
        await using PayrollDbContext db = NewDb();
        return await new PayrollImporter(db).ImportAsync(batch, period);
    }

    private static async Task<PayrollResult> PayAndSaveAsync(PayPeriod period)
    {
        await using PayrollDbContext db = NewDb();
        PayrollRun run = new(new DbEmployeeSource(db, period), Calc,
            new NoReport());
        PayrollResult result = await run.RunAsync(period);
        await new DbRunHistory(db).SaveAsync(result.ToSummary());
        return result;
    }

    private static async Task<decimal> BasicAsync(PayrollDbContext db,
        PayPeriod period, string staffId)
    {
        EmployeeBatch batch = await new DbEmployeeSource(db, period)
            .LoadAsync();
        return ((SalariedEmployee)batch.Employees.Single(
            e => e.StaffId == staffId)).Basic;
    }

    // Saves one change in a fresh DbContext; returns SQL Server's error
    // number if the database refuses it, or 0 if it was saved.
    private static async Task<int> RefusedAsync(Action<PayrollDbContext> change)
    {
        await using PayrollDbContext db = NewDb();
        change(db);
        try
        {
            await db.SaveChangesAsync();
            return 0;
        }
        catch (DbUpdateException ex)
            when (ex.InnerException is SqlException sql)
        {
            return sql.Number;
        }
    }

    private static string? ChecksConnectionString()
    {
        IConfiguration config = new ConfigurationBuilder()
            .AddUserSecrets(typeof(Checks).Assembly, optional: true)
            .AddEnvironmentVariables()
            .Build();
        string? yours = config.GetConnectionString("Payroll");
        if (yours is null)
        {
            return null;
        }
        // Same server and login, a database of the checks' own
        SqlConnectionStringBuilder builder = new(yours)
        {
            InitialCatalog = "SahelPayrollChecks",
        };
        return builder.ConnectionString;
    }

    // src/Payroll.Cli/samples, found from wherever the checks are run
    private static string SamplesFolder()
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        for (; dir is not null; dir = dir.Parent)
        {
            string samples = Path.Combine(dir.FullName, "src", "Payroll.Cli",
                "samples");
            if (Directory.Exists(samples))
            {
                return samples;
            }
        }
        throw new DirectoryNotFoundException("src/Payroll.Cli/samples");
    }

    private static string Names(IEnumerable<IReadOnlyProperty> properties) =>
        string.Join(' ', properties.Select(p => p.Name));

    private static string FirstLine(string text) => text.Split('\n')[0];

    private static void Section(string title)
    {
        Console.WriteLine($"--- {title}");
    }

    private sealed class NoReport : IPayrollReport
    {
        public void Write(PayrollResult result)
        {
        }
    }
}
