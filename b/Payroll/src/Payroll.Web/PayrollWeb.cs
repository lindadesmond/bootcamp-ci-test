using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;
using Microsoft.Extensions.Options;
using Payroll.Hosting;
using Payroll.Web.Auth;
using Payroll.Web.Portal;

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

        // Week 9 Track B: the request DTOs' attributes are checked before an
        // endpoint runs (400 + every problem, as a ValidationProblem)
        builder.Services.AddValidation();
        // A JSON field the DTO does not have is refused, not ignored: a
        // caller cannot slip in "status": "Exited" or a field we never offered
        builder.Services.ConfigureHttpJsonOptions(options =>
            options.SerializerOptions.UnmappedMemberHandling =
                JsonUnmappedMemberHandling.Disallow);
        // Week 10 Track B: who is calling (authentication: the JWT in the
        // Authorization header) and what they may do (authorization: the
        // policies). The signing key is a secret, checked when the app starts.
        builder.Services.AddOptions<JwtOptions>()
            .Bind(builder.Configuration.GetSection(JwtOptions.Section))
            .ValidateOnStart();
        builder.Services.AddSingleton<IValidateOptions<JwtOptions>,
            JwtOptionsValidator>();
        builder.Services.AddSingleton<TokenIssuer>();
        builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer();
        builder.Services.AddOptions<JwtBearerOptions>(
                JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<JwtOptions>>((bearer, jwt) =>
            {
                // Keep the claim names as they are in the token ("role",
                // "name", "sub"), instead of long Microsoft URIs
                bearer.MapInboundClaims = false;
                bearer.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidIssuer = jwt.Value.Issuer,
                    ValidAudience = jwt.Value.Audience,
                    IssuerSigningKey = jwt.Value.Key(),
                    ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
                    NameClaimType = "name",
                    RoleClaimType = "role",
                    // Clocks differ a little between computers; 5 minutes
                    // (the default) is a lot for a 15-minute token
                    ClockSkew = TimeSpan.FromSeconds(30),
                };
            });
        builder.Services.AddPayrollPolicies();
        // Week 14 Track B: whose web pages may read our answers
        builder.Services.AddPortalCors(builder.Configuration);

        // The OpenAPI document: a description of every endpoint, made from
        // the code (routes, DTOs, Results<...> types, WithSummary). Week 10:
        // it says how to sign in, so Swagger UI shows an Authorize button.
        builder.Services.AddOpenApi(options =>
        {
            options.AddDocumentTransformer((document, _, _) =>
            {
                document.Info.Title = "Sahel Fresh Foods Payroll API";
                document.Info.Description = "Week 14 training API: sign in " +
                    "with POST /api/auth/sign-in, then Authorize with the " +
                    "access token.";
                document.Components ??= new OpenApiComponents();
                document.Components.SecuritySchemes =
                    new Dictionary<string, IOpenApiSecurityScheme>
                    {
                        [JwtBearerDefaults.AuthenticationScheme] =
                            new OpenApiSecurityScheme
                            {
                                Type = SecuritySchemeType.Http,
                                Scheme = "bearer",
                                BearerFormat = "JWT",
                            },
                    };
                return Task.CompletedTask;
            });
            // Every endpoint except the anonymous ones needs the token
            options.AddOperationTransformer((operation, context, _) =>
            {
                if (!context.Description.ActionDescriptor.EndpointMetadata
                    .OfType<IAllowAnonymous>().Any())
                {
                    operation.Security ??= [];
                    operation.Security.Add(new OpenApiSecurityRequirement
                    {
                        [new OpenApiSecuritySchemeReference(
                            JwtBearerDefaults.AuthenticationScheme,
                            context.Document)] = [],
                    });
                }
                return Task.CompletedTask;
            });
        });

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
        // 4. While developing only: Swagger UI (a page to try the API) at
        //    /swagger, and below, the OpenAPI document at /openapi/v1.json.
        //    A deployed API does not advertise its own map. (Before the
        //    sign-in check: the page itself is not data.)
        if (app.Environment.IsDevelopment())
        {
            app.UseSwaggerUI(options =>
                options.SwaggerEndpoint("/openapi/v1.json", "Payroll API v1"));
        }
        // Week 14: CORS, BEFORE the sign-in check. The browser's "may I?"
        // (OPTIONS) has no token; and a 401 needs the CORS headers too, or
        // the portal cannot see that it is a 401.
        app.UseCors();
        // 5. Week 10: who is calling (reads the Bearer token), then may
        //    they (the endpoint's policy, or the fallback: signed in)
        app.UseAuthentication();
        app.UseAuthorization();
        // 6. The endpoints. /health stays open: a load balancer asks it.
        app.MapHealthChecks("/health").AllowAnonymous();
        app.MapAuth();
        app.MapPayroll();
        app.MapEmployees();
        app.MapClientErrors();
        if (app.Environment.IsDevelopment())
        {
            app.MapOpenApi().AllowAnonymous();
        }
        return app;
    }
}
