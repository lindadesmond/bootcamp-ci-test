using Microsoft.AspNetCore.Cors.Infrastructure;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;

namespace Payroll.Web.Portal;

// CORS (Week 14): which OTHER sites' pages may read our answers. It is a
// message to BROWSERS. It keeps nobody out: a program that is not a browser
// does not ask. What protects the data is the token.
public static class PortalCors
{
    public static void AddPortalCors(this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddOptions<PortalOptions>()
            .Bind(configuration.GetSection(PortalOptions.Section))
            .ValidateOnStart();
        services.AddSingleton<IValidateOptions<PortalOptions>,
            PortalOptionsValidator>();
        services.AddCors();
        services.AddOptions<CorsOptions>()
            .Configure<IOptions<PortalOptions>>((cors, portal) =>
                cors.AddDefaultPolicy(policy => Allow(policy,
                    portal.Value.Origins)));
    }

    // Exactly what the portal uses. No AllowCredentials: our key is a token
    // that the portal adds itself, not a cookie that the browser adds.
    private static void Allow(CorsPolicyBuilder policy, string[] origins)
    {
        policy.WithOrigins(origins)
            .WithMethods("GET", "POST", "PUT")
            .WithHeaders(HeaderNames.Authorization, HeaderNames.ContentType,
                CorrelationIdMiddleware.Header);
        // A page of another origin may read only a few headers of an answer,
        // unless we name more
        policy.WithExposedHeaders(CorrelationIdMiddleware.Header,
            HeaderNames.RetryAfter);
        // "May I?" once in ten minutes for each address, not before each
        // question
        policy.SetPreflightMaxAge(TimeSpan.FromMinutes(10));
    }
}
