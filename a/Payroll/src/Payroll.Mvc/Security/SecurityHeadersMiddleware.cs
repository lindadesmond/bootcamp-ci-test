using Microsoft.Extensions.Options;

namespace Payroll.Mvc.Security;

// Tells the browser what OUR pages never do (Week 14), so that it can refuse
// it when somebody else tries. A second lock: the first one is to encode
// what people typed.
public sealed class SecurityHeadersMiddleware
{
    public const string ReportPath = "/csp-reports";

    // Everything from our own address, and nothing written INTO the page:
    // no <script>...</script>, no onclick="...", no style="..."
    public static readonly string Policy = string.Join("; ",
        "default-src 'self'",
        "img-src 'self' data:",     // Bootstrap's little arrows are data:
        "object-src 'none'",
        "base-uri 'none'",          // nobody moves our relative addresses
        "form-action 'self'",       // a password goes only to us
        "frame-ancestors 'none'",   // no other site shows us in a frame
        $"report-uri {ReportPath}");

    private readonly RequestDelegate _next;
    private readonly string _cspHeader;

    public SecurityHeadersMiddleware(RequestDelegate next,
        IOptions<SecurityOptions> options)
    {
        _next = next;
        _cspHeader = options.Value.Csp == CspMode.Enforce
            ? "Content-Security-Policy"
            : "Content-Security-Policy-Report-Only";
    }

    public Task InvokeAsync(HttpContext context)
    {
        IHeaderDictionary headers = context.Response.Headers;
        headers[_cspHeader] = Policy;
        // Believe our content types, do not guess (Week 13, for every answer)
        headers.XContentTypeOptions = "nosniff";
        // Another site learns that somebody came from us, not from which page
        headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
        headers["Permissions-Policy"] =
            "camera=(), geolocation=(), microphone=()";
        context.Response.OnStarting(() =>
        {
            // What a signed-in person sees stays out of the browser's cache:
            // after signing out, "Back" must not show a payslip. An answer
            // that says something itself (a style sheet) keeps its own.
            if (context.User.Identity?.IsAuthenticated == true
                && headers.CacheControl.Count == 0)
            {
                headers.CacheControl = "no-store";
            }
            return Task.CompletedTask;
        });
        return _next(context);
    }
}
