using System.Diagnostics;
using Microsoft.Extensions.Options;

namespace Payroll.Web;

// Our own middleware. For every request it:
//  - takes the caller's X-Correlation-Id (or makes one) and sends it back,
//  - opens a logging scope, so every log line of the request carries it,
//  - times the request and logs it: a warning when it is slow.
// A middleware is made ONCE, when the app starts: its constructor may only
// take singletons (IOptionsMonitor is one; IOptionsSnapshot is not).
public sealed partial class CorrelationIdMiddleware
{
    public const string Header = "X-Correlation-Id";

    private readonly RequestDelegate _next;
    private readonly ILogger<CorrelationIdMiddleware> _logger;
    private readonly IOptionsMonitor<RequestTimingOptions> _timing;

    public CorrelationIdMiddleware(RequestDelegate next,
        ILogger<CorrelationIdMiddleware> logger,
        IOptionsMonitor<RequestTimingOptions> timing)
    {
        _next = next;
        _logger = logger;
        _timing = timing;
    }

    // The id of the request being handled (for the ProblemDetails body)
    public static string? Of(HttpContext context) =>
        context.Items[Header] as string;

    public async Task InvokeAsync(HttpContext context)
    {
        string id = Accept(context.Request.Headers[Header])
            ?? Guid.NewGuid().ToString("N");
        context.Items[Header] = id;
        context.Response.OnStarting(() =>
        {
            context.Response.Headers[Header] = id;
            return Task.CompletedTask;
        });

        using IDisposable? scope = _logger.BeginScope(
            "CorrelationId {CorrelationId}", id);
        long started = Stopwatch.GetTimestamp();
        try
        {
            await _next(context);
        }
        finally
        {
            long ms = (long)Stopwatch.GetElapsedTime(started).TotalMilliseconds;
            int limit = _timing.CurrentValue.SlowRequestMilliseconds;
            // The path only: a query string could hold personal data
            if (ms > limit)
            {
                SlowRequest(_logger, context.Request.Method,
                    context.Request.Path, context.Response.StatusCode, ms,
                    limit);
            }
            else
            {
                Request(_logger, context.Request.Method, context.Request.Path,
                    context.Response.StatusCode, ms);
            }
        }
    }

    // Only a short id of letters, digits and dashes is taken from a caller:
    // anything else could forge or flood our log lines.
    private static string? Accept(string? value) =>
        value is { Length: > 0 and <= 64 }
            && value.All(c => char.IsAsciiLetterOrDigit(c) || c == '-')
            ? value
            : null;

    [LoggerMessage(EventId = 200, Level = LogLevel.Information,
        Message = "{Method} {Path} answered {StatusCode} in {Milliseconds} ms")]
    private static partial void Request(ILogger logger, string method,
        string path, int statusCode, long milliseconds);

    [LoggerMessage(EventId = 201, Level = LogLevel.Warning,
        Message = "{Method} {Path} answered {StatusCode} in {Milliseconds} " +
            "ms: slower than {Limit} ms")]
    private static partial void SlowRequest(ILogger logger, string method,
        string path, int statusCode, long milliseconds, int limit);
}
