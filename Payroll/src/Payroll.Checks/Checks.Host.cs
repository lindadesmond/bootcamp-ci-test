using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Payroll.Data;
using Payroll.Domain;
using Payroll.Hosting;
using Payroll.Web;

namespace Payroll.Checks;

// Known answers for Week 7: the container (AddPayroll), the web app's
// pipeline, options and logging. The web app is started for real, on a free
// port, against the checks' own database.
public static partial class Checks
{
    private const string MarchNet = "9136895.08";

    private static async Task Week7Async(string connectionString)
    {
        Section("Week 7 Monday: dependency injection");
        Container(connectionString);
        Section("Week 7 Wednesday: the pipeline and errors");
        LogCapture logs = new();
        WebApplication app = await StartWebAsync(Settings(connectionString),
            logs);
        try
        {
            using HttpClient http = Client(app);
            await EndpointsAsync(http);
            await ErrorsAsync(http);
            await CorrelationAsync(http);
            Section("Week 7 Friday: options and logging");
            await LoggingAsync(logs);
        }
        finally
        {
            await app.StopAsync();
            await app.DisposeAsync();
        }
        await DatabaseDownAsync();
        await OptionsAsync(connectionString);
        await SlowRequestAsync(connectionString);
        Section("Week 7: your own check");
        await MyCheckAsync(connectionString);
    }

    private static void Container(string connectionString)
    {
        ServiceCollection services = new();
        services.AddLogging();
        services.AddPayroll(Settings(connectionString));

        Expect("Lifetimes: DbContext, PayrollService, calculator, tax rules",
            "Scoped Scoped Singleton Singleton",
            () => string.Join(' ', new[]
            {
                typeof(PayrollDbContext), typeof(PayrollService),
                typeof(PayrollCalculator), typeof(ITaxRules),
            }.Select(t => services.Last(d => d.ServiceType == t).Lifetime)));
        Expect("The container builds: every service can be made", "builds",
            () =>
            {
                try
                {
                    using ServiceProvider built = Provider(services, true);
                    return "builds";
                }
                catch (AggregateException ex)
                {
                    // The first service that cannot be made, and why
                    return ex.InnerExceptions[0].InnerException?.Message;
                }
            });

        using ServiceProvider provider = Provider(services, false);
        using IServiceScope one = provider.CreateScope();
        using IServiceScope two = provider.CreateScope();
        Expect("Singleton: two scopes get the same PayrollCalculator", true,
            () => ReferenceEquals(
                one.ServiceProvider.GetRequiredService<PayrollCalculator>(),
                two.ServiceProvider.GetRequiredService<PayrollCalculator>()));
        Expect("Scoped: one PayrollDbContext within a scope", true,
            () => ReferenceEquals(
                one.ServiceProvider.GetRequiredService<PayrollDbContext>(),
                one.ServiceProvider.GetRequiredService<PayrollDbContext>()));
        Expect("Scoped: each scope (request) gets its own PayrollDbContext",
            false,
            () => ReferenceEquals(
                one.ServiceProvider.GetRequiredService<PayrollDbContext>(),
                two.ServiceProvider.GetRequiredService<PayrollDbContext>()));
        Expect("ITaxRules is the 2025 Act's rules", nameof(NigeriaTaxRules2025),
            () => provider.GetRequiredService<ITaxRules>().GetType().Name);
        ExpectRefused<InvalidOperationException>(
            "A scoped service (the DbContext) is refused outside a scope",
            () => provider.GetRequiredService<PayrollDbContext>());
    }

    private static async Task EndpointsAsync(HttpClient http)
    {
        await ExpectAsync("GET /health: 200 Healthy", "200 Healthy",
            async () =>
            {
                HttpResponseMessage r = await http.GetAsync("/health");
                return $"{(int)r.StatusCode} " +
                    await r.Content.ReadAsStringAsync();
            });
        await ExpectAsync("GET /api/about: the employer, from options",
            "Sahel Fresh Foods Ltd",
            async () => (await GetJsonAsync(http, "/api/about"))
                .GetProperty("employer").GetString());
        await ExpectAsync("GET /api/runs: three months, March last",
            $"3 2027-03 {MarchNet}",
            async () =>
            {
                JsonElement runs = await GetJsonAsync(http, "/api/runs");
                JsonElement last = runs[runs.GetArrayLength() - 1];
                return $"{runs.GetArrayLength()} " +
                    $"{last.GetProperty("month").GetString()} " +
                    $"{last.GetProperty("net").GetDecimal()}";
            });
        await ExpectAsync("GET /api/runs/2027-03: totals and 5 departments",
            $"16 {MarchNet} 5",
            async () =>
            {
                JsonElement run = await GetJsonAsync(http, "/api/runs/2027-03");
                JsonElement totals = run.GetProperty("totals");
                return $"{totals.GetProperty("people").GetInt32()} " +
                    $"{totals.GetProperty("net").GetDecimal()} " +
                    $"{run.GetProperty("departments").GetArrayLength()}";
            });
        await ExpectAsync("GET /api/runs/2027-03/compare: 16 agree", "16 0",
            async () =>
            {
                JsonElement c = await GetJsonAsync(http,
                    "/api/runs/2027-03/compare");
                return $"{c.GetProperty("payslips").GetInt32()} " +
                    $"{c.GetProperty("differences").GetArrayLength()}";
            });
    }

    private static async Task ErrorsAsync(HttpClient http)
    {
        await ExpectAsync("A bad month: 400 ProblemDetails, code period.format",
            "400 application/problem+json period.format",
            () => ProblemAsync(http, "/api/runs/2027-13", "code"));
        await ExpectAsync("A month not paid: 404, code run.missing",
            "404 application/problem+json run.missing",
            () => ProblemAsync(http, "/api/runs/2026-06", "code"));
        await ExpectAsync("PayrollDataException: 409 from the handler",
            "409 application/problem+json The payroll data cannot be used",
            () => ProblemAsync(http, "/api/runs/2027-04/compare", "title"));
        await ExpectAsync("The 409 says why (the procedure's message)", true,
            async () => (await ProblemAsync(http, "/api/runs/2027-04/compare",
                "detail")).Contains("No timesheet for CW001"));
        await ExpectAsync("No such URL: 404 with a ProblemDetails body",
            "404 application/problem+json Not Found",
            () => ProblemAsync(http, "/api/nothing", "title"));
    }

    private static async Task CorrelationAsync(HttpClient http)
    {
        await ExpectAsync("X-Correlation-Id: the caller's id is sent back",
            "lagos-42 lagos-42",
            async () =>
            {
                using HttpResponseMessage r = await SendAsync(http,
                    "/api/nothing", "lagos-42");
                return $"{Header(r)} " +
                    await FieldAsync(r, "correlationId");
            });
        await ExpectAsync("X-Correlation-Id: made when the caller sends none",
            32,
            async () =>
            {
                using HttpResponseMessage r = await SendAsync(http, "/health",
                    null);
                return Header(r)?.Count(char.IsAsciiHexDigit) ?? 0;
            });
        await ExpectAsync("X-Correlation-Id: a strange id is not trusted",
            false,
            async () =>
            {
                using HttpResponseMessage r = await SendAsync(http, "/health",
                    "x\"y<script>");
                return Header(r) == "x\"y<script>";
            });
    }

    private static async Task LoggingAsync(LogCapture logs)
    {
        Expect("The middleware logs each request with its correlation id",
            "lagos-42 404",
            () =>
            {
                LogRecord r = logs.Records.Last(r => r.EventId == 200
                    && Equals(r.Values["Path"], "/api/nothing"));
                return $"{r.ScopeValues["CorrelationId"]} " +
                    r.Values["StatusCode"];
            });
        Expect("Log values are kept apart (Month, Payslips), not just text",
            "2027-03 16",
            () =>
            {
                LogRecord r = logs.Records.First(r => r.EventId == 103);
                return $"{r.Values["Month"]} {r.Values["Payslips"]}";
            });
        Expect("The 409 is logged as a warning, naming the data source",
            "Warning usp_RunMonthlyPayroll 2027-04",
            () =>
            {
                LogRecord r = logs.Records.Last(r => r.EventId == 300);
                return $"{r.Level} {r.Values["DataSource"]}";
            });
        await ExpectAsync("No log line holds an employee's name", "",
            async () =>
            {
                await using PayrollDbContext db = NewDb();
                List<string> names = await db.Employees.Select(e => e.Name)
                    .ToListAsync();
                string all = string.Join('\n',
                    logs.Records.Select(r => r.Text));
                return string.Join(", ", names.Where(all.Contains));
            });
    }

    private static async Task DatabaseDownAsync()
    {
        // A server nobody listens on: every query fails at once
        string down = "Server=127.0.0.1,1;Database=Nowhere;User Id=sa;" +
            "Password=nothing;Connect Timeout=2;TrustServerCertificate=True";
        WebApplication app = await StartWebAsync(Settings(down), null);
        try
        {
            using HttpClient http = Client(app);
            await ExpectAsync("Database down: GET /health is 503 Unhealthy",
                "503 Unhealthy",
                async () =>
                {
                    HttpResponseMessage r = await http.GetAsync("/health");
                    return $"{(int)r.StatusCode} " +
                        await r.Content.ReadAsStringAsync();
                });
            await ExpectAsync("Database down: 5xx, a traceId, no error text",
                "True True False",
                async () =>
                {
                    HttpResponseMessage r = await http.GetAsync("/api/runs");
                    string body = await r.Content.ReadAsStringAsync();
                    bool leaks = body.Contains("SqlException")
                        || body.Contains("127.0.0.1");
                    // 500 until Week 14, 503 since
                    return $"{(int)r.StatusCode is 500 or 503} " +
                        $"{body.Contains("traceId")} {leaks}";
                });
        }
        finally
        {
            await app.StopAsync();
            await app.DisposeAsync();
        }
    }

    private static async Task OptionsAsync(string connectionString)
    {
        await ExpectAsync("Options: no Employer - the host refuses to start",
            true,
            async () => (await StartFailureAsync(Settings(connectionString,
                ("Payroll:Employer", null)))).Contains("Employer"));
        await ExpectAsync("Options: ReportMonths 40 is refused (1 to 36)", true,
            async () => (await StartFailureAsync(Settings(connectionString,
                ("Payroll:ReportMonths", "40")))).Contains("ReportMonths"));
        await ExpectAsync("Options: no connection string - says see the README",
            true,
            async () => (await StartFailureAsync(Settings(null)))
                .Contains("see the README"));
        await ExpectAsync("Options: SlowRequestMilliseconds -1 is refused",
            true,
            async () => (await StartFailureAsync(Settings(connectionString,
                ("RequestTiming:SlowRequestMilliseconds", "-1")), web: true))
                .Contains("SlowRequestMilliseconds"));
        await ExpectAsync("Options: ReportMonths 2 - /api/runs has 2 months",
            "2027-02 2027-03",
            async () =>
            {
                WebApplication app = await StartWebAsync(Settings(
                    connectionString, ("Payroll:ReportMonths", "2")), null);
                try
                {
                    using HttpClient http = Client(app);
                    JsonElement runs = await GetJsonAsync(http, "/api/runs");
                    return string.Join(' ', runs.EnumerateArray()
                        .Select(r => r.GetProperty("month").GetString()));
                }
                finally
                {
                    await app.StopAsync();
                    await app.DisposeAsync();
                }
            });
    }

    private static async Task SlowRequestAsync(string connectionString)
    {
        LogCapture logs = new();
        WebApplication app = await StartWebAsync(Settings(connectionString,
            ("RequestTiming:SlowRequestMilliseconds", "0")), logs);
        try
        {
            using HttpClient http = Client(app);
            await http.GetAsync("/api/runs/2027-03/compare");
            Expect("A request slower than the limit is a warning (201)",
                "Warning 0",
                () =>
                {
                    LogRecord r = logs.Records.Single(r => r.EventId == 201);
                    return $"{r.Level} {r.Values["Limit"]}";
                });
        }
        finally
        {
            await app.StopAsync();
            await app.DisposeAsync();
        }
    }

    // TODO 11: add one check of your own below this line (MyCheck)
    private static async Task MyCheckAsync(string connectionString)
    {
        await ExpectAsync("MyCheck: /api/runs/2027-02 has 15 people", 15,
            async () =>
            {
                WebApplication app = await StartWebAsync(
                    Settings(connectionString), null);
                try
                {
                    using HttpClient http = Client(app);
                    JsonElement run = await GetJsonAsync(http,
                        "/api/runs/2027-02");
                    return run.GetProperty("totals").GetProperty("people")
                        .GetInt32();
                }
                finally
                {
                    await app.StopAsync();
                    await app.DisposeAsync();
                }
            });
    }

    // ---- helpers ----

    // The settings a real appsettings.json would give, with changes
    // (a null value removes the setting)
    private static IConfiguration Settings(string? connectionString,
        params (string Key, string? Value)[] changes)
    {
        Dictionary<string, string?> values = new()
        {
            ["Payroll:Employer"] = "Sahel Fresh Foods Ltd",
            ["Payroll:HistoryFolder"] = "history",
            ["Payroll:ReportMonths"] = "12",
            ["RequestTiming:SlowRequestMilliseconds"] = "500",
            ["ConnectionStrings:Payroll"] = connectionString,
            // Week 10: the token settings. A new random key each run: the
            // checks never keep a secret anywhere.
            ["Jwt:Issuer"] = "SahelPayroll",
            ["Jwt:Audience"] = "SahelPayroll.Api",
            ["Jwt:SigningKey"] = SigningKey,
            ["Jwt:AccessTokenMinutes"] = "15",
        };
        foreach ((string key, string? value) in changes)
        {
            values[key] = value;
        }
        return new ConfigurationBuilder().AddInMemoryCollection(values).Build();
    }

    private static readonly string SigningKey = Convert.ToBase64String(
        System.Security.Cryptography.RandomNumberGenerator.GetBytes(48));

    // Week 10: a client that sends a token with these roles (HR and Payroll
    // unless others are asked for), so the Week 7 and Week 9 checks can
    // still call the API. The checks make the token THEMSELVES, with the
    // same key and settings: it does not depend on your TokenIssuer.
    private static HttpClient Client(WebApplication app,
        params string[] roles) =>
        Client(Address(app), roles.Length == 0
            ? Token(["HR", "Payroll"], null)
            : Token(roles, null));

    private static HttpClient Client(string address, string? token)
    {
        HttpClient http = new() { BaseAddress = new(address) };
        if (token is not null)
        {
            http.DefaultRequestHeaders.Authorization = new("Bearer", token);
        }
        return http;
    }

    private static string Token(string[] roles, string? staffId,
        DateTime? expires = null, string? key = null)
    {
        DateTime end = expires ?? DateTime.UtcNow.AddMinutes(15);
        Dictionary<string, object> claims = new()
        {
            ["sub"] = "checks",
            ["name"] = "checks",
            ["role"] = roles,
        };
        if (staffId is not null)
        {
            claims["staff_id"] = staffId;
        }
        return new Microsoft.IdentityModel.JsonWebTokens.JsonWebTokenHandler()
            .CreateToken(new Microsoft.IdentityModel.Tokens
                .SecurityTokenDescriptor
            {
                Issuer = "SahelPayroll",
                Audience = "SahelPayroll.Api",
                Claims = claims,
                IssuedAt = end.AddMinutes(-15),
                NotBefore = end.AddMinutes(-15),
                Expires = end,
                SigningCredentials = new(
                    new Microsoft.IdentityModel.Tokens.SymmetricSecurityKey(
                        System.Text.Encoding.UTF8.GetBytes(key ?? SigningKey)),
                    Microsoft.IdentityModel.Tokens.SecurityAlgorithms
                        .HmacSha256),
            });
    }

    // ValidateOnBuild: every registered service can be made, now.
    // ValidateScopes: a scoped service is never taken outside a scope.
    // (Development turns both on for a web app.)
    private static ServiceProvider Provider(IServiceCollection services,
        bool validateOnBuild) =>
        services.BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateOnBuild = validateOnBuild,
            ValidateScopes = true,
        });

    // The real web app (Payroll.Web), on a free port, in Production unless
    // another environment is asked for
    private static async Task<WebApplication> StartWebAsync(
        IConfiguration settings, LogCapture? logs,
        string environment = "Production")
    {
        WebApplication app = PayrollWeb.Build(["--environment", environment],
            builder =>
            {
                builder.Configuration.AddConfiguration(settings);
                builder.WebHost.UseUrls("http://127.0.0.1:0");
                builder.Logging.ClearProviders();
                if (logs is not null)
                {
                    builder.Logging.AddProvider(logs);
                }
            });
        await app.StartAsync();
        return app;
    }

    // Starts a host with these settings: the message it was refused with,
    // or "started"
    private static async Task<string> StartFailureAsync(IConfiguration settings,
        bool web = false)
    {
        IHost host;
        if (web)
        {
            host = PayrollWeb.Build(["--environment", "Production"], builder =>
            {
                builder.Configuration.AddConfiguration(settings);
                builder.WebHost.UseUrls("http://127.0.0.1:0");
                builder.Logging.ClearProviders();
            });
        }
        else
        {
            HostApplicationBuilder builder = Host.CreateApplicationBuilder(
                new HostApplicationBuilderSettings { Args = [] });
            builder.Configuration.Sources.Clear();
            builder.Configuration.AddConfiguration(settings);
            builder.Logging.ClearProviders();
            builder.Services.AddPayroll(builder.Configuration);
            host = builder.Build();
        }
        try
        {
            await host.StartAsync();
            await host.StopAsync();
            return "started";
        }
        catch (OptionsValidationException ex)
        {
            return ex.Message;
        }
        finally
        {
            if (host is IAsyncDisposable disposable)
            {
                await disposable.DisposeAsync();
            }
            else
            {
                host.Dispose();
            }
        }
    }

    private static string Address(WebApplication app) =>
        app.Services.GetRequiredService<IServer>().Features
            .Get<IServerAddressesFeature>()!.Addresses.First();

    private static async Task<JsonElement> GetJsonAsync(HttpClient http,
        string url)
    {
        using HttpResponseMessage r = await http.GetAsync(url);
        r.EnsureSuccessStatusCode();
        return await r.Content.ReadFromJsonAsync<JsonElement>();
    }

    // "status content-type value-of-field" for an error answer
    private static async Task<string> ProblemAsync(HttpClient http, string url,
        string field)
    {
        using HttpResponseMessage r = await http.GetAsync(url);
        string? value = await FieldAsync(r, field);
        return $"{(int)r.StatusCode} " +
            $"{r.Content.Headers.ContentType?.MediaType} {value}";
    }

    // One field of a JSON answer; "(empty body)" when there is none
    private static async Task<string?> FieldAsync(HttpResponseMessage r,
        string field)
    {
        string text = await r.Content.ReadAsStringAsync();
        if (text.Length == 0)
        {
            return "(empty body)";
        }
        JsonElement body = JsonSerializer.Deserialize<JsonElement>(text);
        return body.TryGetProperty(field, out JsonElement v)
            ? v.ToString()
            : "(none)";
    }

    private static Task<HttpResponseMessage> SendAsync(HttpClient http,
        string url, string? correlationId)
    {
        HttpRequestMessage request = new(HttpMethod.Get, url);
        if (correlationId is not null)
        {
            request.Headers.TryAddWithoutValidation(
                CorrelationIdMiddleware.Header, correlationId);
        }
        return http.SendAsync(request);
    }

    private static string? Header(HttpResponseMessage r) =>
        r.Headers.TryGetValues(CorrelationIdMiddleware.Header,
            out IEnumerable<string>? values)
            ? values.Single()
            : null;
}
