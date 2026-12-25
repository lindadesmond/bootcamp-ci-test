using System.Diagnostics;
using Microsoft.AspNetCore.Mvc.Controllers;
using Payroll.Domain;

namespace Payroll.Mvc;

// Measure first, then make it faster (Week 14). For every page: how long it
// took, and how often it asked the database. In the log always; while
// developing also in the browser's own tools (F12, Network, Timing).
// Made ONCE, when the app starts - so the counter, which belongs to one
// request, comes to InvokeAsync and not to the constructor.
public sealed partial class RequestTimingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly IHostEnvironment _environment;
    private readonly ILogger<RequestTimingMiddleware> _logger;

    public RequestTimingMiddleware(RequestDelegate next,
        IHostEnvironment environment,
        ILogger<RequestTimingMiddleware> logger)
    {
        _next = next;
        _environment = environment;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context, IQueryCounter queries)
    {
        long started = Stopwatch.GetTimestamp();
        if (_environment.IsDevelopment())
        {
            // Headers go out BEFORE the body: this runs at the last moment
            context.Response.OnStarting(() =>
            {
                context.Response.Headers["Server-Timing"] =
                    $"app;dur={Milliseconds(started)}, " +
                    $"sql;desc=\"{queries.Count} queries\"";
                return Task.CompletedTask;
            });
        }
        await _next(context);
        // Pages only: a style sheet has no controller
        if (context.GetEndpoint()?.Metadata
            .GetMetadata<ControllerActionDescriptor>() is { } page)
        {
            // "Employees.Details", not the address: that can hold a staff id,
            // a name somebody searched for, or any text a stranger typed
            Request(_logger, context.Request.Method,
                $"{page.ControllerName}.{page.ActionName}",
                context.Response.StatusCode, Milliseconds(started),
                queries.Count);
        }
    }

    private static long Milliseconds(long started) =>
        (long)Stopwatch.GetElapsedTime(started).TotalMilliseconds;

    [LoggerMessage(EventId = 210, Level = LogLevel.Information,
        Message = "{Method} {Page} answered {StatusCode} in {Milliseconds} " +
            "ms, {Queries} queries")]
    private static partial void Request(ILogger logger, string method,
        string page, int statusCode, long milliseconds, int queries);
}
