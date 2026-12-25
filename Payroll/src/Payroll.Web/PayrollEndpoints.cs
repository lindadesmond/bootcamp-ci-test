using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.Options;
using Payroll.Domain;
using Payroll.Hosting;

namespace Payroll.Web;

// The endpoints: read-only JSON. Each one is thin - it checks the input,
// calls PayrollService (taken from the request's scope) and turns the
// answer into an HTTP result.
public static class PayrollEndpoints
{
    public static void MapPayroll(this IEndpointRouteBuilder app)
    {
        RouteGroupBuilder api = app.MapGroup("/api");
        api.MapGet("/about", About);
        api.MapGet("/runs", RunsAsync);
        api.MapGet("/runs/{month}", RunAsync);
        api.MapGet("/runs/{month}/compare", CompareAsync);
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

    // An expected problem (Week 4's Error) as a ProblemDetails answer
    private static ProblemHttpResult Problem(int status, Error error) =>
        TypedResults.Problem(statusCode: status, title: error.Message,
            extensions: new Dictionary<string, object?>
            {
                ["code"] = error.Code,
            });
}
