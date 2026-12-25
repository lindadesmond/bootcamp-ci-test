using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Payroll.Domain;

namespace Payroll.Hosting;

// What the program does with the payroll, for any host: the console program
// and the web app both call these methods and stay thin. Since Week 8 it asks
// only for ports (interfaces from Payroll.Domain): it does not know that SQL
// Server and EF Core answer them. Registered as scoped - its adapters are.
public sealed class PayrollService
{
    private readonly IEmployeeStore _employees;
    private readonly IPayRunStore _runs;
    private readonly IPayslipCrossCheck _crossCheck;
    private readonly IPayrollFigures _figures;
    private readonly PayrollCalculator _calculator;
    private readonly PayrollOptions _options;
    private readonly ILogger<PayrollService> _logger;

    public PayrollService(IEmployeeStore employees, IPayRunStore runs,
        IPayslipCrossCheck crossCheck, IPayrollFigures figures,
        PayrollCalculator calculator, IOptions<PayrollOptions> options,
        ILogger<PayrollService> logger)
    {
        _employees = employees;
        _runs = runs;
        _crossCheck = crossCheck;
        _figures = figures;
        _calculator = calculator;
        _options = options.Value;
        _logger = logger;
    }

    public async Task<ImportSummary> ImportAsync(EmployeeBatch batch,
        PayPeriod period)
    {
        ImportSummary done = await _employees.ImportAsync(batch, period);
        _figures.ForgetStaff();
        Log.Imported(_logger, period.Key, done.NewEmployees,
            done.UpdatedEmployees, done.Rejected.Count);
        return done;
    }

    // Pays a month from the database and saves the run.
    public async Task<Result<PayrollResult>> PayAsync(PayPeriod period,
        IPayrollReport report)
    {
        if (await _runs.IsPaidAsync(period))
        {
            Log.AlreadyPaid(_logger, period.Key);
            return Result<PayrollResult>.Failure("run.paid",
                $"{period} has already been paid");
        }
        PayrollRun run = new(_employees.ForMonth(period), _calculator, report);
        PayrollResult result = await run.RunAsync(period);
        await _runs.SaveAsync(result.ToSummary());
        _figures.ForgetRuns();      // AFTER saving: one more month is paid
        Log.Paid(_logger, period.Key, result.Totals.People, result.Totals.Net);
        return Result<PayrollResult>.Success(result);
    }

    public Task<List<RunSummary>> HistoryAsync() => _runs.LoadAllAsync();

    // The last ReportMonths paid months, oldest first
    public async Task<List<MonthTotals>> RecentRunsAsync()
    {
        IReadOnlyList<MonthTotals> all = await _figures.MonthsAsync();
        return all.TakeLast(_options.ReportMonths).ToList();
    }

    public async Task<Result<RunDetails>> FindRunAsync(PayPeriod period)
    {
        MonthTotals? totals = (await _figures.MonthsAsync())
            .SingleOrDefault(m => m.Month == period.Key);
        IReadOnlyList<DepartmentCost>? costs =
            await _figures.CostsAsync(period);
        if (totals is null || costs is null)
        {
            return Result<RunDetails>.Failure("run.missing",
                $"{period} has not been paid");
        }
        return Result<RunDetails>.Success(new RunDetails(totals, costs));
    }

    // Everything the dashboard shows about one month (Week 12): the latest
    // paid month when none is asked for. The totals may come from memory;
    // the payslips are about people, so they are read each time (Week 14).
    public async Task<Result<MonthDashboard>> DashboardAsync(
        PayPeriod? period = null)
    {
        List<MonthTotals> months = [.. await _figures.MonthsAsync()];
        int index = period is null
            ? months.Count - 1
            : months.FindIndex(m => m.Month == period.Key);
        if (index < 0)
        {
            return Result<MonthDashboard>.Failure("run.missing",
                "that month has not been paid");
        }
        RunSummary run = (await _runs.LoadAsync(
            PayPeriod.Parse(months[index].Month).Value))!;
        return Result<MonthDashboard>.Success(new MonthDashboard(
            months.Select(m => m.Month).ToList(),
            months[index],
            index > 0 ? months[index - 1] : null,
            PayrollAnalytics.CostByDepartment(run),
            run.Payslips));
    }

    // Somebody pressed "Refresh": the console program may have paid a month
    public void ForgetFigures()
    {
        _figures.ForgetRuns();
        _figures.ForgetStaff();
    }

    // The C# calculator and usp_RunMonthlyPayroll, from the same rows.
    // Nothing is saved.
    public async Task<Comparison> CompareAsync(PayPeriod period)
    {
        PayrollRun run = new(_employees.ForMonth(period), _calculator,
            new SilentReport());
        List<PayslipLine> csharp = (await run.RunAsync(period)).ToSummary()
            .Payslips.OrderBy(p => p.StaffId, StringComparer.Ordinal).ToList();
        List<PayslipLine> sql = await _crossCheck.TryMonthAsync(period);
        List<string> differences = PayslipComparison.Differences(csharp, sql);
        Log.Compared(_logger, period.Key, csharp.Count, differences.Count);
        return new Comparison(period.Key, csharp.Count, differences);
    }
}
