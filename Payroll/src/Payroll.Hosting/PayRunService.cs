using Payroll.Domain;

namespace Payroll.Hosting;

// What a form needs before somebody can pay a month (Week 13 Track B)
public record NextRun(string Month, int Days, List<CasualWorker> Casuals);

// Paying a month through the API: months are paid in order, one at a time,
// with a timesheet for every casual worker. The figures come from
// PayrollService and the C# calculator, as they always have.
public sealed class PayRunService
{
    public const string PaidCode = "run.paid";
    public const string OrderCode = "run.order";
    public const string FirstCode = "run.first";
    public const string DaysCode = "timesheet.days";
    public const string MissingCode = "timesheet.missing";
    public const string UnknownCode = "timesheet.unknown";

    private readonly IPayRunStore _runs;
    private readonly ITimesheets _timesheets;
    private readonly PayrollService _payroll;

    public PayRunService(IPayRunStore runs, ITimesheets timesheets,
        PayrollService payroll)
    {
        _runs = runs;
        _timesheets = timesheets;
        _payroll = payroll;
    }

    public async Task<Result<NextRun>> NextAsync()
    {
        Result<PayPeriod> next = await NextMonthAsync();
        return next.IsSuccess
            ? Result<NextRun>.Success(new NextRun(next.Value.Key,
                next.Value.Days, await _timesheets.WorkersAsync(next.Value)))
            : Result<NextRun>.Failure(next.Error!);
    }

    // Everything is checked before anything is saved
    public async Task<Result<RunDetails>> PayAsync(PayPeriod period,
        IReadOnlyCollection<(string StaffId, int Days)> timesheets)
    {
        if (await _runs.IsPaidAsync(period))
        {
            return Fail(PaidCode, $"{period} has already been paid");
        }
        Result<PayPeriod> next = await NextMonthAsync();
        if (!next.IsSuccess)
        {
            return Result<RunDetails>.Failure(next.Error!);
        }
        if (next.Value.Key != period.Key)
        {
            return Fail(OrderCode, $"The next month to pay is {next.Value}");
        }
        List<string> staff = (await _timesheets.WorkersAsync(period))
            .Select(w => w.StaffId).ToList();
        List<string> given = timesheets.Select(t => t.StaffId).ToList();
        if (staff.Except(given).ToList() is { Count: > 0 } missing)
        {
            return Fail(MissingCode,
                $"No timesheet for {string.Join(", ", missing)}");
        }
        if (given.Count != staff.Count)       // a stranger, or one twice
        {
            return Fail(UnknownCode, "A timesheet is not for a casual " +
                "worker of this month, or is there twice");
        }
        if (timesheets.Any(t => t.Days < 0 || t.Days > period.Days))
        {
            return Fail(DaysCode,
                $"{period} has {period.Days} days: give 0 to {period.Days}");
        }

        // If paying fails after this, the timesheets are there to be
        // replaced by the next try: nothing is paid twice
        await _timesheets.SaveAsync(period,
            timesheets.ToDictionary(t => t.StaffId, t => t.Days));
        Result<PayrollResult> paid = await _payroll.PayAsync(period,
            new SilentReport());
        return paid.IsSuccess
            ? await _payroll.FindRunAsync(period)
            : Result<RunDetails>.Failure(paid.Error!);
    }

    // The month after the last one paid
    private async Task<Result<PayPeriod>> NextMonthAsync()
    {
        List<MonthTotals> paid = await _runs.MonthTotalsAsync();
        if (paid.Count == 0)
        {
            return Result<PayPeriod>.Failure(FirstCode, "Nothing is paid " +
                "yet: pay the first month with the console program");
        }
        DateOnly start = PayPeriod.Parse(paid[^1].Month).Value.Start
            .AddMonths(1);
        return Result<PayPeriod>.Success(
            new PayPeriod(start.Year, start.Month));
    }

    private static Result<RunDetails> Fail(string code, string message) =>
        Result<RunDetails>.Failure(code, message);
}
