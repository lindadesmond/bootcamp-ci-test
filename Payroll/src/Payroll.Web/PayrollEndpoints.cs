using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.Options;
using Payroll.Domain;
using Payroll.Hosting;
using Payroll.Web.Auth;
using Payroll.Web.Contracts;

namespace Payroll.Web;

// The endpoints: JSON, read-only but for POST /api/runs (Week 13). Each one
// is thin - it checks the input,
// calls PayrollService (taken from the request's scope) and turns the
// answer into an HTTP result.
public static class PayrollEndpoints
{
    public static void MapPayroll(this IEndpointRouteBuilder app)
    {
        RouteGroupBuilder api = app.MapGroup("/api").WithTags("Pay runs");
        // Week 10: anyone signed in may ask /about (the fallback policy);
        // the pay runs are for the Payroll role
        api.MapGet("/about", About);
        api.MapGet("/runs", RunsAsync).RequireAuthorization(Policies.ReadPay);
        api.MapGet("/runs/{month}", RunAsync)
            .RequireAuthorization(Policies.ReadPay);
        api.MapGet("/runs/{month}/compare", CompareAsync)
            .RequireAuthorization(Policies.ReadPay);
        // Week 13: paying a month. "next" is not a month: the router
        // prefers a fixed word to {month}.
        api.MapGet("/runs/next", NextRunAsync)
            .RequireAuthorization(Policies.ChangePay)
            .WithSummary("The next month to pay, and who needs a timesheet")
            .ProducesProblem(StatusCodes.Status409Conflict);
        api.MapPost("/runs", CreateRunAsync)
            .RequireAuthorization(Policies.ChangePay)
            .WithSummary("Pay a month: save its timesheets, work it out, " +
                "keep the run")
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status409Conflict);
    }

    public record AboutAnswer(string Employer, string Environment,
        int ReportMonths);

    private static Ok<AboutAnswer> About(IOptions<PayrollOptions> options,
        IHostEnvironment environment) =>
        TypedResults.Ok(new AboutAnswer(options.Value.Employer,
            environment.EnvironmentName, options.Value.ReportMonths));

    private static async Task<Ok<List<MonthTotals>>> RunsAsync(
        PayrollService payroll) =>
        TypedResults.Ok(await payroll.RecentRunsAsync());

    private static async Task<Results<Ok<RunDetails>, ProblemHttpResult>>
        RunAsync(string month, PayrollService payroll)
    {
        Result<PayPeriod> period = PayPeriod.Parse(month);
        if (!period.IsSuccess)
        {
            return Problem(StatusCodes.Status400BadRequest, period.Error!);
        }
        Result<RunDetails> run = await payroll.FindRunAsync(period.Value);
        return run.IsSuccess
            ? TypedResults.Ok(run.Value)
            : Problem(StatusCodes.Status404NotFound, run.Error!);
    }

    private static async Task<Results<Ok<Comparison>, ProblemHttpResult>>
        CompareAsync(string month, PayrollService payroll)
    {
        Result<PayPeriod> period = PayPeriod.Parse(month);
        if (!period.IsSuccess)
        {
            return Problem(StatusCodes.Status400BadRequest, period.Error!);
        }
        // A month the procedure refuses throws PayrollDataException:
        // PayrollExceptionHandler answers it (409)
        return TypedResults.Ok(await payroll.CompareAsync(period.Value));
    }

    private static async Task<Results<Ok<NextRun>, ProblemHttpResult>>
        NextRunAsync(PayRunService runs)
    {
        Result<NextRun> next = await runs.NextAsync();
        return next.IsSuccess
            ? TypedResults.Ok(next.Value)
            : Problem(StatusCodes.Status409Conflict, next.Error!);
    }

    // 201 Created, with the run in the body and its address in Location
    private static async Task<Results<Created<RunDetails>,
        ProblemHttpResult>> CreateRunAsync(CreateRunRequest request,
        PayRunService runs)
    {
        Result<PayPeriod> period = PayPeriod.Parse(request.Month!);
        if (!period.IsSuccess)
        {
            return Problem(StatusCodes.Status400BadRequest, period.Error!);
        }
        Result<RunDetails> paid = await runs.PayAsync(period.Value,
            request.Timesheets!.Select(t => (t.StaffId!, t.DaysWorked!.Value))
                .ToList());
        if (paid.IsSuccess)
        {
            return TypedResults.Created($"/api/runs/{period.Value.Key}",
                paid.Value);
        }
        return Problem(paid.Error!.Code switch
        {
            // About the request itself; the others are about the payroll now
            PayRunService.DaysCode or PayRunService.MissingCode
                or PayRunService.UnknownCode =>
                StatusCodes.Status400BadRequest,
            _ => StatusCodes.Status409Conflict,
        }, paid.Error);
    }

    // An expected problem (Week 4's Error) as a ProblemDetails answer
    private static ProblemHttpResult Problem(int status, Error error) =>
        TypedResults.Problem(statusCode: status, title: error.Message,
            extensions: new Dictionary<string, object?>
            {
                ["code"] = error.Code,
            });
}
