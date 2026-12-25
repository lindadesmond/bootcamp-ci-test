using Microsoft.AspNetCore.Diagnostics;
using Payroll.Domain;

namespace Payroll.Web;

// Called by UseExceptionHandler for every exception an endpoint throws.
// A PayrollDataException is an expected problem with the data (a month with
// no timesheets, a month already paid): 409 Conflict, with the reason.
// Anything else is a bug or an outage: return false, and the middleware
// answers 500 with a trace id - never the exception's text, which could
// show a server name, SQL or personal data.
public sealed partial class PayrollExceptionHandler : IExceptionHandler
{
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
        if (exception is not PayrollDataException data)
        {
            return false;
        }
        DataProblem(_logger, data.DataSource);
        httpContext.Response.StatusCode = StatusCodes.Status409Conflict;
        return await _problems.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            Exception = exception,
            ProblemDetails =
            {
                Status = StatusCodes.Status409Conflict,
                Title = "The payroll data cannot be used",
                Detail = data.Message,
            },
        });
    }

    [LoggerMessage(EventId = 300, Level = LogLevel.Warning,
        Message = "Refused: a problem with the data in {DataSource}")]
    private static partial void DataProblem(ILogger logger, string dataSource);
}
