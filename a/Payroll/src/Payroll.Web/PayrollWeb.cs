using Microsoft.Extensions.Options;
using Payroll.Hosting;

namespace Payroll.Web;

// Builds the web app: the services, then the middleware pipeline. A method
// (not just Program.cs) so the checks can start the same app on a free port.
public static class PayrollWeb
{
    public static WebApplication Build(string[] args,
        Action<WebApplicationBuilder>? adjust = null)
    {
        WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

        builder.Services.AddPayroll(builder.Configuration);
        builder.Services.AddOptions<RequestTimingOptions>()
            .Bind(builder.Configuration
                .GetSection(RequestTimingOptions.Section))
            .ValidateOnStart();
        builder.Services.AddSingleton<IValidateOptions<RequestTimingOptions>,
            RequestTimingOptionsValidator>();

        // Every error answer is a ProblemDetails (RFC 9457) JSON body; each
        // carries the request's correlation id
        builder.Services.AddProblemDetails(options =>
            options.CustomizeProblemDetails = context =>
                context.ProblemDetails.Extensions["correlationId"] =
                    CorrelationIdMiddleware.Of(context.HttpContext));
        builder.Services.AddExceptionHandler<PayrollExceptionHandler>();
        builder.Services.AddHealthChecks()
            .AddCheck<DatabaseHealthCheck>("database");

        adjust?.Invoke(builder);
        WebApplication app = builder.Build();

        // The pipeline, in order: each middleware wraps the ones after it.
        // 1. Correlation id, logging scope and timing: outermost, so even
        //    errors are timed and logged with the id
        app.UseMiddleware<CorrelationIdMiddleware>();
        // 2. Exceptions from anything below become a ProblemDetails answer
        app.UseExceptionHandler();
        // 3. An empty 404 (no such URL) gets a ProblemDetails body too
        app.UseStatusCodePages();
        // 4. The endpoints
        app.MapHealthChecks("/health");
        app.MapPayroll();
        return app;
    }
}
