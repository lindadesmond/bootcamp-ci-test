using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Payroll.Mvc.Security;

namespace Payroll.Mvc.Controllers;

// POST /csp-reports: the browser's complaints (Week 14). It sends them by
// itself: without a token, and from the sign-in page too. So this action is
// open to all - and does nothing but write one line in the log.
[AllowAnonymous]
[IgnoreAntiforgeryToken]
[Route(SecurityHeadersMiddleware.ReportPath)]
public sealed partial class CspReportsController : Controller
{
    private const int MaxBytes = 8 * 1024;

    private readonly ILogger<CspReportsController> _logger;

    public CspReportsController(ILogger<CspReportsController> logger)
    {
        _logger = logger;
    }

    // No error page: nobody looks at the answer
    [HttpPost("")]
    [SkipStatusCodePages]
    public async Task<IActionResult> Add(CancellationToken cancellationToken)
    {
        // No length, or more than a report needs: do not even read it
        if (Request.ContentLength is not (> 0 and <= MaxBytes))
        {
            return StatusCode(StatusCodes.Status413PayloadTooLarge);
        }
        CspReport? report;
        try
        {
            using JsonDocument json = await JsonDocument.ParseAsync(
                Request.Body, cancellationToken: cancellationToken);
            report = CspReport.Read(json);
        }
        catch (JsonException)
        {
            report = null;
        }
        if (report is null)
        {
            return BadRequest();
        }
        Violation(_logger, report.Page, report.Directive, report.Blocked);
        return NoContent();
    }

    [LoggerMessage(EventId = 211, Level = LogLevel.Warning,
        Message = "{Page} breaks the content policy: {Directive}, {Blocked}")]
    private static partial void Violation(ILogger logger, string page,
        string directive, string blocked);
}
