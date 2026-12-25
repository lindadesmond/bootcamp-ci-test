using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace Payroll.Web.Portal;

// What the portal tells us about a mistake in ITSELF (Week 14). We never see
// the browser's console of a colleague in Kano; this log we do see.
public sealed record ClientErrorReport(
    [property: Required, StringLength(300)] string? Message,
    [property: Required, StringLength(200)] string? Page);

public static partial class ClientErrorEndpoints
{
    private const int MaxBytes = 2 * 1024;

    public static void MapClientErrors(this IEndpointRouteBuilder app) =>
        // Signed in only (the fallback policy): strangers cannot fill our log
        app.MapPost("/api/client-errors", Add).WithTags("Portal")
            .WithMetadata(new RequestSizeLimitAttribute(MaxBytes))
            .WithSummary("The portal reports a mistake in one of its pages")
            .ProducesValidationProblem();

    // 204: nothing to say. The request's correlation id is in the log line's
    // scope, and it is the reference the person has on the screen.
    private static NoContent Add(ClientErrorReport report,
        ILoggerFactory loggers)
    {
        ClientError(loggers.CreateLogger(typeof(ClientErrorEndpoints)),
            OneLine(report.Page!), OneLine(report.Message!));
        return TypedResults.NoContent();
    }

    // A line break could fake a second line in the log
    private static string OneLine(string text) =>
        new([.. text.Select(c => char.IsControl(c) ? ' ' : c)]);

    [LoggerMessage(EventId = 310, Level = LogLevel.Warning,
        Message = "The portal failed on {Page}: {ClientMessage}")]
    private static partial void ClientError(ILogger logger, string page,
        string clientMessage);
}
