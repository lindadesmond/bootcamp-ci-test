using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Payroll.Data;
using Payroll.Domain;
using Payroll.Hosting;
using Payroll.Web.Auth;

namespace Payroll.Checks;

// Known answers for Week 10 Track B: accounts (Identity), access and refresh
// tokens (JWT), and who may call what (roles and policies). The checks add
// four accounts to the checks' database, each with a new random password.
public static partial class Checks
{
    private static readonly string Password = NewPassword();

    private static async Task Week10Async(string connectionString)
    {
        Section("Week 10: Identity - accounts and passwords");
        // Without the tables every check below fails (it does not stop)
        await AccountsBuiltAsync(connectionString);
        MovableClock clock = new();
        ServiceCollection services = new();
        services.AddLogging();
        services.AddSingleton<TimeProvider>(clock);
        services.AddPayroll(Settings(connectionString));
        await using ServiceProvider provider = Provider(services, false);
        await AccountsAsync(provider, connectionString);

        Section("Week 10: refresh tokens");
        await RefreshTokensAsync(provider, clock, connectionString);

        Section("Week 10: JWT access tokens");
        LogCapture logs = new();
        WebApplication app = await StartWebAsync(Settings(connectionString),
            logs);
        try
        {
            string address = Address(app);
            AccessTokens(app);
            await SigningInAsync(address);
            Section("Week 10: roles and policies");
            await RolesAsync(app, address);
            await TokensOverHttpAsync(address);
            Expect("Logs say a sign-in failed, never who or with what",
                "108 (none)",
                () => (logs.Records.Any(r => r.EventId == 108) ? "108 " : "")
                    + Problems(logs.Records.Select(r => r.Text)
                        .Where(t => t.Contains("check.") ||
                            t.Contains(Password))));
        }
        finally
        {
            await app.StopAsync();
            await app.DisposeAsync();
        }
        await JwtSettingsAsync(connectionString);
        await OpenApiSignInAsync(connectionString);
        AuthLayers();
        Section("Week 10: your own check");
        await MyAuthCheckAsync(connectionString);
    }

    // The accounts tables, made by the AccountsDbContext migrations
    private static async Task AccountsBuiltAsync(string connectionString)
    {
        try
        {
            await using AccountsDbContext db = new(
                AccountsDbContext.Options(connectionString));
            await db.Database.MigrateAsync();
            Pass("The accounts migrations build their tables");
        }
        catch (Exception ex)
        {
            Fail($"The accounts migrations build their tables: " +
                $"{ex.GetType().Name}: {FirstLine(ex.Message)}");
        }
        await using AccountsDbContext accounts = new(
            AccountsDbContext.Options(connectionString));
        Expect("No accounts model changes are waiting for a migration", false,
            () => accounts.Database.HasPendingModelChanges());
        await ExpectAsync("The three roles are seed data", "Employee HR Payroll",
            async () => string.Join(' ', await accounts.Roles
                .Select(r => r.Name).OrderBy(n => n).ToListAsync()));
    }

    private static async Task AccountsAsync(ServiceProvider provider,
        string connectionString)
    {
        async Task<Result<Account>> AddAsync(string user, string password,
            string role, string? staffId = null)
        {
            await using AsyncServiceScope scope = provider.CreateAsyncScope();
            return await scope.ServiceProvider
                .GetRequiredService<AccountService>()
                .AddAsync(user, password, role, staffId);
        }

        await ExpectAsync("An HR account is added, with the HR role", "HR",
            async () => string.Join(' ',
                (await AddAsync("check.hr", Password, "HR")).Value.Roles));
        await AddAsync("check.pay", Password, "Payroll");
        await ExpectAsync("An Employee account keeps their staff id", "SF001",
            async () => (await AddAsync("check.self", Password, "Employee",
                "SF001")).Value.StaffId);
        await AddAsync("check.locked", Password, "Payroll");
        await ExpectAsync("The password is stored as a hash, never itself",
            "True False",
            async () =>
            {
                await using AccountsDbContext db = new(
                    AccountsDbContext.Options(connectionString));
                string hash = (await db.Users
                    .SingleAsync(u => u.UserName == "check.hr")).PasswordHash!;
                return $"{hash.Length > 60} {hash.Contains(Password)}";
            });
        await ExpectAsync("A short, simple password is refused (12+, digit, " +
            "upper case)", "account.refused 12",
            async () =>
            {
                Error e = (await AddAsync("check.weak", "short", "HR")).Error!;
                return $"{e.Code} {(e.Message.Contains("12") ? "12" : "?")}";
            });
        await ExpectAsync("A user name already taken is refused",
            "account.refused",
            async () => (await AddAsync("check.hr", Password, "HR"))
                .Error?.Code);
        await ExpectAsync("An unknown role is refused", "account.role",
            async () => (await AddAsync("check.boss", Password, "Boss"))
                .Error?.Code);
        await ExpectAsync("Employee accounts need a staff id on the payroll",
            "account.staffId account.staffId account.staffId",
            async () => string.Join(' ',
                (await AddAsync("check.e1", Password, "Employee")).Error?.Code,
                (await AddAsync("check.e2", Password, "Employee", "SF999"))
                    .Error?.Code,
                (await AddAsync("check.e3", Password, "HR", "SF001"))
                    .Error?.Code));

        async Task<Account?> CheckAsync(string user, string password)
        {
            await using AsyncServiceScope scope = provider.CreateAsyncScope();
            return await scope.ServiceProvider
                .GetRequiredService<IAccountStore>()
                .CheckPasswordAsync(user, password);
        }

        await ExpectAsync("The right password: the account; wrong or unknown: " +
            "nothing", "check.pay (none) (none)",
            async () => $"{(await CheckAsync("check.pay", Password))?.UserName} " +
                $"{(await CheckAsync("check.pay", "Wrong-password-1"))?.UserName
                    ?? "(none)"} " +
                $"{(await CheckAsync("check.nobody", Password))?.UserName
                    ?? "(none)"}");
        await ExpectAsync("Five wrong passwords lock the account 15 minutes",
            "(none) 15",
            async () =>
            {
                for (int i = 0; i < 5; i++)
                {
                    await CheckAsync("check.locked", "Wrong-password-1");
                }
                Account? right = await CheckAsync("check.locked", Password);
                await using AccountsDbContext db = new(
                    AccountsDbContext.Options(connectionString));
                DateTimeOffset end = (await db.Users.SingleAsync(
                    u => u.UserName == "check.locked")).LockoutEnd!.Value;
                return $"{right?.UserName ?? "(none)"} " +
                    $"{Math.Round((end - DateTimeOffset.UtcNow).TotalMinutes)}";
            });
        await ExpectAsync("A wrong password and an unknown user get the SAME " +
            "answer", true,
            async () =>
            {
                await using AsyncServiceScope scope =
                    provider.CreateAsyncScope();
                AccountService accounts = scope.ServiceProvider
                    .GetRequiredService<AccountService>();
                Error wrong = (await accounts.SignInAsync("check.pay",
                    "Wrong-password-1")).Error!;
                Error unknown = (await accounts.SignInAsync("check.nobody",
                    Password)).Error!;
                Error locked = (await accounts.SignInAsync("check.locked",
                    Password)).Error!;
                return wrong == unknown && unknown == locked;
            });
    }

    private static async Task RefreshTokensAsync(ServiceProvider provider,
        MovableClock clock, string connectionString)
    {
        async Task<Result<SignedIn>> UseAsync(
            Func<AccountService, Task<Result<SignedIn>>> call)
        {
            // A crash (a TODO not written yet) becomes a failed Result, so
            // the checks that use it fail one by one instead of stopping
            try
            {
                await using AsyncServiceScope scope =
                    provider.CreateAsyncScope();
                return await call(scope.ServiceProvider
                    .GetRequiredService<AccountService>());
            }
            catch (Exception ex)
            {
                return Result<SignedIn>.Failure("crashed", ex.GetType().Name);
            }
        }

        Result<SignedIn> signedIn = await UseAsync(a =>
            a.SignInAsync("check.hr", Password));
        SignedIn first = signedIn.IsSuccess ? signedIn.Value
            : new SignedIn(new Account("", "", [], null), "", default);
        Expect("A refresh token is 32 random bytes, base64url (43 characters)",
            "43 True",
            () => $"{first.RefreshToken.Length} " +
                $"{first.RefreshToken.All(c => char.IsAsciiLetterOrDigit(c)
                    || c is '-' or '_')}");
        await ExpectAsync("The database keeps its SHA-256 hash, not the token",
            "True False",
            async () =>
            {
                await using AccountsDbContext db = new(
                    AccountsDbContext.Options(connectionString));
                List<string> hashes = await db.RefreshTokens
                    .Select(t => t.TokenHash).ToListAsync();
                return $"{hashes.Contains(AccountService.Hash(first.RefreshToken))} " +
                    $"{hashes.Contains(first.RefreshToken)}";
            });
        Expect("It lasts 7 days", 7,
            () => (int)Math.Round((first.RefreshExpires - clock.GetUtcNow())
                .TotalDays));

        Result<SignedIn> second = await UseAsync(a =>
            a.RefreshAsync(first.RefreshToken));
        Expect("Refreshing gives a NEW refresh token (rotation)", true,
            () => second.IsSuccess &&
                second.Value.RefreshToken != first.RefreshToken);
        await ExpectAsync("The old one then fails: refresh.invalid",
            "refresh.invalid",
            async () => (await UseAsync(a => a.RefreshAsync(
                first.RefreshToken))).Error?.Code);
        await ExpectAsync("...and its reuse cancelled the new one too " +
            "(theft detected)", "refresh.invalid",
            async () => (await UseAsync(a => a.RefreshAsync(
                second.Value.RefreshToken))).Error?.Code);

        Result<SignedIn> third = await UseAsync(a => a.SignInAsync("check.hr",
            Password));
        await ExpectAsync("After signing out, the refresh token fails",
            "refresh.invalid",
            async () =>
            {
                await using (AsyncServiceScope scope =
                    provider.CreateAsyncScope())
                {
                    await scope.ServiceProvider
                        .GetRequiredService<AccountService>()
                        .SignOutAsync(third.Value.RefreshToken);
                }
                return (await UseAsync(a => a.RefreshAsync(
                    third.Value.RefreshToken))).Error?.Code;
            });
        Result<SignedIn> fourth = await UseAsync(a =>
            a.SignInAsync("check.hr", Password));
        await ExpectAsync("Eight days later, an unused refresh token has expired",
            "refresh.invalid",
            async () =>
            {
                clock.Move(TimeSpan.FromDays(8));
                Result<SignedIn> late = await UseAsync(a =>
                    a.RefreshAsync(fourth.Value.RefreshToken));
                clock.Move(TimeSpan.FromDays(-8));
                return late.Error?.Code;
            });
        await ExpectAsync("A made-up refresh token fails the same way",
            "refresh.invalid",
            async () => (await UseAsync(a => a.RefreshAsync("not-a-token")))
                .Error?.Code);
    }

    // The access token TokenIssuer makes, read back
    private static void AccessTokens(WebApplication app)
    {
        TokenIssuer issuer = app.Services.GetRequiredService<TokenIssuer>();
        Account amaka = new("id-1", "amaka.self", ["Employee"], "SF001");
        // Made inside each check, so a missing TokenIssuer fails them all
        Lazy<string> made = new(() => issuer.Create(amaka).Token);
        Expect("A JWT has three parts: header.payload.signature", 3,
            () => made.Value.Split('.').Length);
        Expect("Its header says HS256", "HS256",
            () => Part(made.Value, 0).GetProperty("alg").GetString());
        Expect("Its payload: issuer, audience, name, role, staff id",
            "SahelPayroll SahelPayroll.Api amaka.self Employee SF001",
            () =>
            {
                JsonElement p = Part(made.Value, 1);
                return string.Join(' ', p.GetProperty("iss").GetString(),
                    p.GetProperty("aud").GetString(),
                    p.GetProperty("name").GetString(),
                    p.GetProperty("role").GetString(),
                    p.GetProperty("staff_id").GetString());
            });
        Expect("It lives 15 minutes (exp - iat)", 900,
            () => Part(made.Value, 1).GetProperty("exp").GetInt32()
                - Part(made.Value, 1).GetProperty("iat").GetInt32());
        Expect("HR and Payroll tokens carry no staff id", false,
            () => Part(issuer.Create(new Account("id-2", "x", ["HR"], null))
                .Token, 1).TryGetProperty("staff_id", out _));
    }

    private static async Task SigningInAsync(string address)
    {
        using HttpClient anonymous = Client(address, null);
        await ExpectAsync("POST /api/auth/sign-in: 200, a Bearer token for " +
            "900 seconds", "200 Bearer 900",
            async () =>
            {
                (int status, JsonElement body) = await CallAsync(anonymous,
                    HttpMethod.Post, "/api/auth/sign-in",
                    new { userName = "check.pay", password = Password });
                return $"{status} {body.GetProperty("tokenType")} " +
                    $"{body.GetProperty("expiresIn")}";
            });
        await ExpectAsync("A wrong password: 401 signin.failed",
            "401 signin.failed",
            () => StatusAndCodeAsync(anonymous, HttpMethod.Post,
                "/api/auth/sign-in",
                new { userName = "check.pay", password = "Wrong-password-1" }));
        await ExpectAsync("No password at all: 400, a validation problem",
            "400 (no code)",
            () => StatusAndCodeAsync(anonymous, HttpMethod.Post,
                "/api/auth/sign-in", new { userName = "check.pay" }));
        await ExpectAsync("GET /api/auth/me reads the token: name and roles",
            "check.self Employee SF001",
            async () =>
            {
                using HttpClient self = await SignedInAsync(address,
                    "check.self");
                JsonElement me = (await CallAsync(self, HttpMethod.Get,
                    "/api/auth/me")).Body;
                return $"{me.GetProperty("userName")} " +
                    $"{me.GetProperty("roles")[0]} {me.GetProperty("staffId")}";
            });
    }

    private static async Task RolesAsync(WebApplication app, string address)
    {
        using HttpClient nobody = Client(address, null);
        using HttpClient hr = await SignedInAsync(address, "check.hr");
        using HttpClient pay = await SignedInAsync(address, "check.pay");
        using HttpClient self = await SignedInAsync(address, "check.self");

        // list, add (an empty body), payslips, runs, own payslips
        async Task<string> MatrixAsync(HttpClient http) => string.Join(' ',
            (await CallAsync(http, HttpMethod.Get, "/api/employees")).Status,
            (await CallAsync(http, HttpMethod.Post, "/api/employees",
                new { })).Status,
            (await CallAsync(http, HttpMethod.Get,
                "/api/employees/SF002/payslips")).Status,
            (await CallAsync(http, HttpMethod.Get, "/api/runs")).Status,
            (await CallAsync(http, HttpMethod.Get, "/api/me/payslips")).Status);

        await ExpectAsync("No token: 401 everywhere", "401 401 401 401 401",
            () => MatrixAsync(nobody));
        await ExpectAsync("HR: people yes (400 = got past the door), pay no",
            "200 400 403 403 403", () => MatrixAsync(hr));
        await ExpectAsync("Payroll: read people and pay, change nobody",
            "200 403 200 200 403", () => MatrixAsync(pay));
        await ExpectAsync("Employee: only their own payslips",
            "403 403 403 403 200", () => MatrixAsync(self));
        await ExpectAsync("401 and 403 answers are ProblemDetails",
            "application/problem+json application/problem+json",
            async () =>
            {
                using HttpResponseMessage a = await nobody.GetAsync(
                    "/api/employees");
                using HttpResponseMessage b = await self.GetAsync(
                    "/api/employees");
                return $"{a.Content.Headers.ContentType?.MediaType} " +
                    $"{b.Content.Headers.ContentType?.MediaType}";
            });
        await ExpectAsync("A 401 says how to sign in: WWW-Authenticate: Bearer",
            "Bearer",
            async () =>
            {
                using HttpResponseMessage r = await nobody.GetAsync(
                    "/api/employees");
                return r.Headers.WwwAuthenticate.FirstOrDefault()?.Scheme;
            });
        await ExpectAsync("Amaka's own March payslip: net 335,935.00",
            "335,935.00",
            async () => (await CallAsync(self, HttpMethod.Get,
                "/api/me/payslips/2027-03")).Body.GetProperty("net")
                .GetDecimal().ToString("N2"));
        await ExpectAsync("Her own payslips: 3 (January to March)", 3,
            async () => (await CallAsync(self, HttpMethod.Get,
                "/api/me/payslips")).Body.GetArrayLength());
        await ExpectAsync("An Employee token with no staff id: 403", 403,
            async () =>
            {
                using HttpClient odd = Client(address,
                    Token(["Employee"], null));
                return (await CallAsync(odd, HttpMethod.Get,
                    "/api/me/payslips")).Status;
            });
        await ExpectAsync("Tokens the API did not make are refused: another " +
            "key, expired", "401 401",
            async () =>
            {
                using HttpClient forged = Client(address, Token(["HR"], null,
                    key: Convert.ToBase64String(RandomNumberGenerator
                        .GetBytes(48))));
                using HttpClient old = Client(address, Token(["HR"], null,
                    expires: DateTime.UtcNow.AddMinutes(-5)));
                return $"{(await CallAsync(forged, HttpMethod.Get,
                    "/api/employees")).Status} " +
                    $"{(await CallAsync(old, HttpMethod.Get,
                        "/api/employees")).Status}";
            });
        await ExpectAsync("/health needs no token", 200,
            async () => (await CallAsync(nobody, HttpMethod.Get, "/health",
                raw: true)).Status);
        await ExpectAsync("Closed by default: an unknown URL without a token " +
            "is 401", 401,
            async () => (await CallAsync(nobody, HttpMethod.Get, "/api/nothing",
                raw: true)).Status);
        Expect("Every /api endpoint names a policy, except sign-in and the " +
            "few for anyone signed in", "(none)",
            () => Problems(app.Services.GetRequiredService<EndpointDataSource>()
                .Endpoints.OfType<RouteEndpoint>()
                .Where(e => e.RoutePattern.RawText!.StartsWith("/api"))
                .Where(e => e.Metadata.GetMetadata<IAllowAnonymous>() is null
                    && !e.Metadata.GetOrderedMetadata<IAuthorizeData>()
                        .Any(a => a.Policy is not null))
                .Select(e => e.RoutePattern.RawText!)
                .Where(p => p is not "/api/about" and not "/api/auth/me"
                    and not "/api/client-errors")));   // Week 14
        Expect("Sign-in, refresh and sign-out are open to anyone",
            "/api/auth/refresh /api/auth/sign-in /api/auth/sign-out",
            () => string.Join(' ', app.Services
                .GetRequiredService<EndpointDataSource>().Endpoints
                .OfType<RouteEndpoint>()
                .Where(e => e.Metadata.GetMetadata<IAllowAnonymous>() is not null
                    && e.RoutePattern.RawText!.StartsWith("/api"))
                .Select(e => e.RoutePattern.RawText).Order()));
    }

    private static async Task TokensOverHttpAsync(string address)
    {
        using HttpClient anonymous = Client(address, null);
        JsonElement first = (await CallAsync(anonymous, HttpMethod.Post,
            "/api/auth/sign-in",
            new { userName = "check.pay", password = Password })).Body;
        string refresh = first.ValueKind == JsonValueKind.Object
            && first.TryGetProperty("refreshToken", out JsonElement r)
            ? r.GetString()! : "";
        await ExpectAsync("POST /api/auth/refresh: 200, a new pair", "200 True",
            async () =>
            {
                (int status, JsonElement body) = await CallAsync(anonymous,
                    HttpMethod.Post, "/api/auth/refresh",
                    new { refreshToken = refresh });
                return $"{status} " +
                    $"{body.GetProperty("refreshToken").GetString() != refresh}";
            });
        await ExpectAsync("The same refresh token again: 401 refresh.invalid",
            "401 refresh.invalid",
            () => StatusAndCodeAsync(anonymous, HttpMethod.Post,
                "/api/auth/refresh", new { refreshToken = refresh }));
        await ExpectAsync("POST /api/auth/sign-out: 204", 204,
            async () => (await CallAsync(anonymous, HttpMethod.Post,
                "/api/auth/sign-out", new { refreshToken = "anything" }))
                .Status);
    }

    // The signing key is checked when the app starts
    private static async Task JwtSettingsAsync(string connectionString)
    {
        await ExpectAsync("No signing key: the app refuses to start",
            true,
            async () => (await StartFailureAsync(Settings(connectionString,
                ("Jwt:SigningKey", null)), web: true)).Contains("SigningKey"));
        await ExpectAsync("A signing key under 32 characters is refused",
            true,
            async () => (await StartFailureAsync(Settings(connectionString,
                ("Jwt:SigningKey", "too-short-a-key")), web: true))
                .Contains("SigningKey"));
        Expect("appsettings.json has no signing key in it", false,
            () => File.ReadAllText(Path.Combine(
                Path.GetDirectoryName(SamplesFolder())!, "..", "Payroll.Web",
                "appsettings.json")).Contains("SigningKey"));
    }

    private static async Task OpenApiSignInAsync(string connectionString)
    {
        Section("Week 10: Swagger and Postman know about sign-in");
        WebApplication dev = await StartWebAsync(Settings(connectionString),
            null, "Development");
        try
        {
            using HttpClient anonymous = Client(Address(dev), null);
            JsonElement doc = (await CallAsync(anonymous, HttpMethod.Get,
                "/openapi/v1.json")).Body;
            Expect("The document declares the Bearer scheme (http, bearer)",
                "http bearer",
                () =>
                {
                    JsonElement b = doc.GetProperty("components")
                        .GetProperty("securitySchemes").GetProperty("Bearer");
                    return $"{b.GetProperty("type")} {b.GetProperty("scheme")}";
                });
            Expect("Protected operations need it; sign-in does not",
                "True False",
                () =>
                {
                    JsonElement paths = doc.GetProperty("paths");
                    return $"{paths.GetProperty("/api/employees")
                        .GetProperty("get").TryGetProperty("security", out _)} " +
                        $"{paths.GetProperty("/api/auth/sign-in")
                        .GetProperty("post").TryGetProperty("security", out _)}";
                });
            PostmanSignIn();
            await ExpectAsync("Swagger UI and the document need no token",
                "200 200",
                async () => $"{(await CallAsync(anonymous, HttpMethod.Get,
                    "/swagger/index.html", raw: true)).Status} " +
                    $"{(await CallAsync(anonymous, HttpMethod.Get,
                        "/openapi/v1.json", raw: true)).Status}");
        }
        finally
        {
            await dev.StopAsync();
            await dev.DisposeAsync();
        }
    }

    // postman/: signs in first, sends a Bearer token, keeps no password
    private static void PostmanSignIn()
    {
        string folder = Path.Combine(Path.GetDirectoryName(SamplesFolder())!,
            "..", "..", "postman");
        string collection = Path.Combine(folder,
            "SahelPayroll.postman_collection.json");
        string environment = Path.Combine(folder,
            "local.postman_environment.json");
        if (!File.Exists(collection) || !File.Exists(environment))
        {
            Fail("Postman: both files are in postman/");
            return;
        }
        JsonElement c = JsonDocument.Parse(File.ReadAllText(collection))
            .RootElement;
        Expect("Postman: the first folder signs in", "0 Signing in",
            () => c.GetProperty("item")[0].GetProperty("name").GetString());
        Expect("Postman: requests send a Bearer token unless they say not",
            "bearer",
            () => c.GetProperty("auth").GetProperty("type").GetString());
        Expect("Postman: the environment holds no password", "(none)",
            () => Problems(JsonDocument.Parse(File.ReadAllText(environment))
                .RootElement.GetProperty("values").EnumerateArray()
                .Where(v => v.GetProperty("key").GetString()!
                    .Contains("Password") &&
                    v.GetProperty("value").GetString() != "")
                .Select(v => v.GetProperty("key").GetString()!)));
    }

    private static void AuthLayers()
    {
        Section("Week 10: the layers still hold");
        Expect("Only Payroll.Data knows Identity's EF Core stores", "(none)",
            () => Problems(Uses(HostingCode).Concat(Uses(WebCode))
                .Where(n => n.StartsWith("Microsoft.AspNetCore.Identity"))));
        Expect("AccountService asks only for ports, a clock and a logger",
            "(none)",
            () => Problems(typeof(AccountService).GetConstructors()
                .SelectMany(c => c.GetParameters())
                .Select(p => p.ParameterType)
                .Where(t => t.Assembly != DomainCode && t != typeof(TimeProvider)
                    && !t.Assembly.GetName().Name!
                        .StartsWith("Microsoft.Extensions"))
                .Select(t => t.Name)));
    }

    // TODO 12: add one check of your own for sign-in or roles
    // (MyAuthCheckAsync)
    private static async Task MyAuthCheckAsync(string connectionString)
    {
        WebApplication app = await StartWebAsync(Settings(connectionString),
            null);
        try
        {
            using HttpClient self = await SignedInAsync(Address(app),
                "check.self");
            await ExpectAsync("MyAuthCheck: an Employee cannot read the " +
                "department list", 403,
                async () => (await CallAsync(self, HttpMethod.Get,
                    "/api/departments")).Status);
        }
        finally
        {
            await app.StopAsync();
            await app.DisposeAsync();
        }
    }

    // ---- helpers ----

    // Signs in over HTTP, as a real client does; a client with that token
    private static async Task<HttpClient> SignedInAsync(string address,
        string userName)
    {
        using HttpClient anonymous = Client(address, null);
        (int status, JsonElement body) = await CallAsync(anonymous,
            HttpMethod.Post, "/api/auth/sign-in",
            new { userName, password = Password });
        return Client(address, status == 200
            ? body.GetProperty("accessToken").GetString()
            : null);
    }

    // One part of a JWT, decoded: base64url, then JSON
    private static JsonElement Part(string token, int index)
    {
        string part = token.Split('.')[index].Replace('-', '+')
            .Replace('_', '/');
        part = part.PadRight(part.Length + (4 - part.Length % 4) % 4, '=');
        return JsonSerializer.Deserialize<JsonElement>(
            Convert.FromBase64String(part));
    }

    // 16 random characters and Aa1: passes the password rules
    private static string NewPassword() =>
        Convert.ToBase64String(RandomNumberGenerator.GetBytes(12))
            .Replace('+', 'x').Replace('/', 'y') + "Aa1";

    // A clock the checks can move (refresh tokens expire after 7 days)
    private sealed class MovableClock : TimeProvider
    {
        private TimeSpan _offset;

        public override DateTimeOffset GetUtcNow() =>
            DateTimeOffset.UtcNow + _offset;

        public void Move(TimeSpan by) => _offset += by;
    }
}
