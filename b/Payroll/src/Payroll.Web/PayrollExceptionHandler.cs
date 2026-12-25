using Microsoft.AspNetCore.Diagnostics;
using Payroll.Domain;

namespace Payroll.Web;

// Called by UseExceptionHandler for every exception an endpoint throws.
// A PayrollDataException is an expected problem with the data (a month with
// no timesheets, a month already paid): 409 Conflict, with the reason.
// A PayrollUnavailableException (Week 14): the database is away, 503 Service
// Unavailable, and when to try again.
// Anything else is a bug or an outage: return false, and the middleware
// answers 500 with a trace id - never the exception's text, which could
// show a server name, SQL or personal data.
public sealed partial class PayrollExceptionHandler : IExceptionHandler
{
    private const string RetryAfterSeconds = "10";

    private readonly IProblemDetailsService _problems;
    private readonly ILogger<PayrollExceptionHandler> _logger;

    public PayrollExceptionHandler(IProblemDetailsService problems,
        ILogger<PayrollExceptionHandler> logger)
    {
        _problems = problems;
        _logger = logger;
    }

    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext,
        Exception exception, CancellationToken cancellationToken)
    {
        if (Unavailable(exception))
        {
            Unavailable(_logger);
            httpContext.Response.Headers.RetryAfter = RetryAfterSeconds;
            return await WriteAsync(httpContext, exception,
                StatusCodes.Status503ServiceUnavailable,
                "The payroll is not available at the moment", null,
                "payroll.unavailable");
        }
        if (exception is not PayrollDataException data)
        {
            return false;
        }
        DataProblem(_logger, data.DataSource);
        return await WriteAsync(httpContext, exception,
            StatusCodes.Status409Conflict, "The payroll data cannot be used",
            data.Message, null);
    }

    // EF Core sometimes puts an exception of its own around ours
    private static bool Unavailable(Exception? exception) =>
        exception is PayrollUnavailableException
        || (exception is not null && Unavailable(exception.InnerException));

    private ValueTask<bool> WriteAsync(HttpContext httpContext,
        Exception exception, int status, string title, string? detail,
        string? code)
    {
        httpContext.Response.StatusCode = status;
        ProblemDetailsContext problem = new()
        {
            HttpContext = httpContext,
            Exception = exception,
            ProblemDetails = { Status = status, Title = title, Detail = detail },
        };
        if (code is not null)
        {
            problem.ProblemDetails.Extensions["code"] = code;
        }
        return _problems.TryWriteAsync(problem);
    }

    [LoggerMessage(EventId = 301, Level = LogLevel.Error,
        Message = "The payroll database cannot be reached")]
    private static partial void Unavailable(ILogger logger);

    [LoggerMessage(EventId = 300, Level = LogLevel.Warning,
        Message = "Refused: a problem with the data in {DataSource}")]
    private static partial void DataProblem(ILogger logger, string dataSource);
}
