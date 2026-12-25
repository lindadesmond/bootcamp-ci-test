using System.Net;
using System.Net.Http.Headers;
using System.Reflection;
using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Payroll.Data;
using Payroll.Domain;
using Payroll.Hosting;
using Payroll.Mvc.Auth;

namespace Payroll.Checks;

// Known answers for Week 11 Track A: accounts, the sign-in cookie, policies
// and sessions. The app is started for real; a small browser signs in as
// four people and keeps each one's cookies. A clock the checks can move
// makes half an hour pass at once.
public static partial class Checks
{
    // Made up on every run: the accounts live in the checks' own database
    private static readonly string Password =
        $"Check-{Guid.NewGuid():N}-9a";

    private static async Task Week11Async(string connectionString)
    {
        Section("Week 11: accounts and passwords");
        await AccountsBuiltAsync(connectionString);
        await AccountsAsync(connectionString);

        LogCapture logs = new();
        MovableClock clock = new();
        WebApplication app = await StartMvcAsync(Settings(connectionString),
            services => services.Replace(
                ServiceDescriptor.Singleton<TimeProvider>(clock)), logs);
        try
        {
            string address = Address(app);
            Section("Week 11: signing in with a cookie");
            await SignInPageAsync(address);
            CookieAndClaims(app);
            await SigningInAsync(address);
            Expect("Logs say a sign-in failed, never who or with what",
                "108 (none)",
                () => (logs.Records.Any(r => r.EventId == 108) ? "108 " : "")
                    + Problems(logs.Records.Select(r => r.Text)
                        .Where(t => t.Contains("check.") ||
                            t.Contains(Password))));
            Section("Week 11: policies and roles");
            EveryPageIsClosed(app);
            await StrangersAsync(address);
            await RolesAsync(address);
            await PagesByRoleAsync(address);
            Section("Week 11: sessions, signing out, lockout");
            await SignOutAsync(address);
            await SessionsAsync(address, clock, connectionString);
        }
        finally
        {
            await app.StopAsync();
            await app.DisposeAsync();
        }
        Section("Week 11: your own check");
        await MySignInCheckAsync(connectionString);
    }

    // ---- accounts ----

    private static async Task AccountsBuiltAsync(string connectionString)
    {
        await using AccountsDbContext db = new(
            AccountsDbContext.Options(connectionString));
        await db.Database.MigrateAsync();
        await ExpectAsync("The accounts tables, with three roles",
            "Employee HR Payroll",
            async () => string.Join(' ', await db.Roles
                .Select(r => r.Name).OrderBy(n => n).ToListAsync()));
    }

    // Asks AccountService one question in a scope of its own, as a request
    private static async Task<T> AccountServiceAsync<T>(
        string connectionString, Func<AccountService, Task<T>> ask)
    {
        ServiceCollection services = new();
        services.AddLogging();
        services.AddPayroll(Settings(connectionString));
        await using ServiceProvider provider = Provider(services, false);
        await using AsyncServiceScope scope = provider.CreateAsyncScope();
        return await ask(scope.ServiceProvider
            .GetRequiredService<AccountService>());
    }

    private static async Task AccountsAsync(string connectionString)
    {
        Task<T> Ask<T>(Func<AccountService, Task<T>> ask) =>
            AccountServiceAsync(connectionString, ask);
        async Task<string> SignIn(string user, string password)
        {
            Result<Account> r = await Ask(s => s.SignInAsync(user, password));
            return r.IsSuccess ? r.Value.UserName : r.Error!.Code;
        }

        await ExpectAsync("Accounts are added: HR, Payroll, an Employee",
            "check.hr HR, check.pay Payroll, check.self Employee SF001",
            async () =>
            {
                await Ask(s => s.AddAsync("check.hr", Password, "HR", null));
                await Ask(s => s.AddAsync("check.pay", Password, "Payroll",
                    null));
                await Ask(s => s.AddAsync("check.self", Password, "Employee",
                    "SF001"));
                return string.Join(", ", (await Ask(s => s.ListAsync()))
                    .Select(a => $"{a.UserName} {a.Roles[0]} {a.StaffId}"
                        .Trim()));
            });
        foreach (string user in new[] { "check.locked", "check.gone",
            "check.moved" })
        {
            await Ask(s => s.AddAsync(user, Password, "Payroll", null));
        }
        await ExpectAsync("The right password signs in", "check.hr",
            () => SignIn("check.hr", Password));
        await ExpectAsync("A wrong password and an unknown user: the same " +
            "answer", "signin.failed signin.failed",
            async () => $"{await SignIn("check.hr", "Wrong-password-1")} " +
                await SignIn("nobody", Password));
        await ExpectAsync("Five wrong passwords lock the account: the right " +
            "one is refused too", "check.locked signin.failed",
            async () =>
            {
                string before = await SignIn("check.locked", Password);
                for (int i = 0; i < 5; i++)
                {
                    await SignIn("check.locked", "Wrong-password-1");
                }
                return $"{before} {await SignIn("check.locked", Password)}";
            });
        await ExpectAsync("A right password starts the count again",
            "check.hr",
            async () =>
            {
                for (int round = 0; round < 2; round++)
                {
                    for (int i = 0; i < 3; i++)
                    {
                        await SignIn("check.hr", "Wrong-password-1");
                    }
                    await SignIn("check.hr", Password);
                }
                return await SignIn("check.hr", Password);
            });
        await ExpectAsync("users unlock ends the lockout", "check.locked",
            async () =>
            {
                await Ask(s => s.UnlockAsync("check.locked"));
                return await SignIn("check.locked", Password);
            });
    }

    // ---- signing in ----

    private static async Task SignInPageAsync(string address)
    {
        using Browser b = new(address);
        (int status, string html, _) = await b.GetAsync(
            "/account/sign-in?returnUrl=%2Fruns");
        Expect("GET /account/sign-in: 200, a form that posts",
            "200 post", () => $"{status} {Attribute(html, "form", "method")}");
        Expect("...a user name, and a password box that hides the typing",
            "text password",
            () => $"{Attribute(Input(html, "UserName"), "input", "type")} " +
                Attribute(Input(html, "Password"), "input", "type"));
        Expect("...that keeps the page the person wanted",
            "/account/sign-in?returnUrl=%2Fruns",
            () => WebUtility.HtmlDecode(Attribute(html, "form", "action")));
    }

    private static void CookieAndClaims(WebApplication app)
    {
        Expect("Cookie settings: 30 idle minutes, renewed by use; where to " +
            "sign in, where 'not allowed' is",
            "payroll.signin 30 True /account/sign-in /account/denied",
            () =>
            {
                CookieAuthenticationOptions o = app.Services
                    .GetRequiredService<IOptionsMonitor<
                        CookieAuthenticationOptions>>()
                    .Get(CookieAuthenticationDefaults.AuthenticationScheme);
                return $"{o.Cookie.Name} {o.ExpireTimeSpan.TotalMinutes} " +
                    $"{o.SlidingExpiration} {o.LoginPath} " +
                    o.AccessDeniedPath;
            });
        Expect("An account becomes claims: name, role, staff id",
            "amaka.self True False SF001 id-1",
            () =>
            {
                ClaimsPrincipal p = SignInCookie.PrincipalFor(new Account(
                    "id-1", "amaka.self", ["Employee"], "SF001"));
                return $"{p.Identity?.Name} {p.IsInRole("Employee")} " +
                    $"{p.IsInRole("HR")} {p.FindFirstValue("staff_id")} " +
                    p.FindFirstValue("sub");
            });
        Expect("...and an HR account has no staff_id claim", "amina.hr True",
            () =>
            {
                ClaimsPrincipal p = SignInCookie.PrincipalFor(new Account(
                    "id-2", "amina.hr", ["HR"], null));
                return $"{p.Identity?.Name} " +
                    !p.HasClaim(c => c.Type == "staff_id");
            });
    }

    private static async Task SigningInAsync(string address)
    {
        using (Browser b = new(address))
        {
            await ExpectAsync("A sign-in without the anti-forgery token: 400",
                400,
                async () => (await b.PostAsync("/account/sign-in",
                    [("UserName", "check.hr"), ("Password", Password)],
                    withToken: false)).Status);
            await ExpectAsync("Nothing typed: an error on each field",
                "Password UserName",
                async () => string.Join(' ', ErrorFields((await b.PostAsync(
                    "/account/sign-in", [("UserName", ""), ("Password", "")]))
                    .Html).Order()));
            await ExpectAsync("A wrong password: the form again, one message " +
                "for the whole form, no cookie",
                "200 Wrong user name or password False",
                async () =>
                {
                    (int status, string html, _) = await b.PostAsync(
                        "/account/sign-in", [("UserName", "check.hr"),
                            ("Password", "Wrong-password-1")]);
                    return $"{status} {FormError(html)} {b.IsSignedIn}";
                });
            await ExpectAsync("The password is never sent back in the page",
                false,
                async () => (await b.PostAsync("/account/sign-in",
                    [("UserName", "nobody"), ("Password", Password)])).Html
                    .Contains(Password));
        }

        using Browser hr = new(address);
        (int code, _, string? location) = await hr.PostAsync(
            "/account/sign-in", [("UserName", "check.hr"),
                ("Password", Password)]);
        Expect("The right password: 302 to the home page, with a cookie",
            "302 / True", () => $"{code} {location} {hr.IsSignedIn}");
        Expect("The cookie: HttpOnly, SameSite=Lax, Secure in Production",
            "httponly samesite=lax secure",
            () => string.Join(' ', new[] { "httponly", "samesite=lax",
                "secure" }.Where(a => hr.SignInAttributes.Contains(a))));
        Expect("It is a session cookie: closing the browser ends it", false,
            () => hr.SignInAttributes.Length == 0
                || hr.SignInAttributes.Contains("expires="));
        await ExpectAsync("The next page knows who it is", "check.hr",
            async () => SignedInName((await hr.GetAsync("/")).Html));

        async Task<string?> Lands(string returnUrl)
        {
            using Browser b = new(address);
            return (await b.PostAsync("/account/sign-in?returnUrl=" +
                Uri.EscapeDataString(returnUrl), [("UserName", "check.pay"),
                    ("Password", Password)])).Location;
        }
        await ExpectAsync("After signing in: on to the page they wanted",
            "/runs/2027-03", () => Lands("/runs/2027-03"));
        await ExpectAsync("...but never to another site (open redirect)",
            "/ / /",
            async () => $"{await Lands("https://evil.example/")} " +
                $"{await Lands("//evil.example")} " +
                $"{await Lands("/\\evil.example")}");
    }

    // ---- policies ----

    private static void EveryPageIsClosed(WebApplication app)
    {
        List<(string Action, Endpoint Endpoint)> actions = app.Services
            .GetRequiredService<EndpointDataSource>().Endpoints
            .Select(e => (e.Metadata.GetMetadata<ControllerActionDescriptor>(),
                e))
            .Where(x => x.Item1 is not null)
            .Select(x => ($"{x.Item1!.ControllerName}.{x.Item1.ActionName}",
                x.e))
            .ToList();
        Expect("The fallback policy: a page that names no policy still " +
            "needs a signed-in person", true,
            () => app.Services.GetRequiredService<IOptions<
                AuthorizationOptions>>().Value.FallbackPolicy is not null);
        Expect("Open to strangers: only signing in, 'not allowed', the " +
            "error pages and (Week 14) a browser's complaints",
            "Account.Denied Account.SignIn CspReports.Add Home.Error " +
                "Home.Status",
            () => string.Join(' ', actions
                .Where(a => a.Endpoint.Metadata
                    .GetMetadata<IAllowAnonymous>() is not null)
                .Select(a => a.Action).Distinct().Order()));
        string Policy(string action) => string.Join('+', actions
            .First(a => a.Action == action).Endpoint.Metadata
            .GetOrderedMetadata<IAuthorizeData>()
            .Select(a => a.Policy).Distinct().Order());
        Expect("Everything in Employees needs ReadStaff; changes need " +
            "ChangeStaff too",
            "ReadStaff ReadStaff ChangeStaff+ReadStaff " +
            "ChangeStaff+ReadStaff ChangeStaff+ReadStaff " +
            "ChangeStaff+ReadStaff",
            () => string.Join(' ', new[] { "Index", "Details", "Create",
                "Edit", "Leave", "StaffIdFree" }
                .Select(a => Policy($"Employees.{a}"))));
        Expect("Runs need ReadPay; My payslips needs OwnPay",
            "ReadPay ReadPay OwnPay",
            () => $"{Policy("Runs.Index")} {Policy("Runs.Details")} " +
                Policy("MyPayslips.Index"));
    }

    private static async Task StrangersAsync(string address)
    {
        using Browser b = new(address);
        await ExpectAsync("Not signed in: sent to the sign-in page, which " +
            "remembers where they were going",
            "302 /account/sign-in?ReturnUrl=%2Femployees%2FSF001",
            async () =>
            {
                (int status, _, string? to) = await b.GetAsync(
                    "/employees/SF001");
                return $"{status} {to?.Replace(address, "")}";
            });
        await ExpectAsync("...also from an address that does not exist: a " +
            "stranger learns nothing", 302,
            async () => (await b.GetAsync("/nothing-here")).Status);
        await ExpectAsync("The sign-in page's styles and scripts are open",
            "200 200",
            async () => $"{(await b.GetAsync(
                "/lib/bootstrap/dist/css/bootstrap.min.css")).Status} " +
                (await b.GetAsync("/lib/jquery/dist/jquery.min.js")).Status);
        await ExpectAsync("A forged cookie is ignored", 302,
            async () =>
            {
                using Browser forger = new(address);
                forger.SetCookie("payroll.signin", "CfDJ8AAAA-made-up");
                return (await forger.GetAsync("/employees")).Status;
            });
    }

    // Who gets which page: 200, or "denied" (302 to /account/denied)
    private static async Task RolesAsync(string address)
    {
        string[] pages = ["/employees", "/employees/SF001", "/employees/new",
            "/employees/SF001/edit", "/runs", "/my-payslips"];
        foreach ((string user, string expected) in new[]
        {
            ("check.hr", "yes yes yes yes no no"),
            ("check.pay", "yes yes no no yes no"),
            ("check.self", "no no no no no yes"),
        })
        {
            await ExpectAsync($"{user}: list, person, add, edit, runs, my " +
                "payslips", expected,
                async () =>
                {
                    using Browser b = new(address);
                    await b.SignInAsync(user);
                    List<string> answers = [];
                    foreach (string page in pages)
                    {
                        (int status, _, string? to) = await b.GetAsync(page);
                        answers.Add(status == 200 ? "yes"
                            : to?.Contains("/account/denied") == true ? "no"
                            : $"{status}");
                    }
                    return string.Join(' ', answers);
                });
        }
        await ExpectAsync("A POST is checked too: Payroll cannot record " +
            "that someone left", "302 /account/denied",
            async () =>
            {
                using Browser b = new(address);
                await b.SignInAsync("check.pay");
                (int status, _, string? to) = await b.PostAsync(
                    "/employees/SF001/leave", [("LastDay", "2027-04-30")],
                    tokenFrom: "/");
                return $"{status} {Regex.Match(to ?? "", "/account/denied")}";
            });
        await ExpectAsync("'Not allowed' is a page of ours, with status 403",
            "403 True",
            async () =>
            {
                using Browser b = new(address);
                await b.SignInAsync("check.self");
                (int status, string html, _) =
                    await b.GetAsync("/account/denied");
                return $"{status} {html.Contains("check.self")}";
            });
    }

    private static async Task PagesByRoleAsync(string address)
    {
        async Task<string> PageAs(string user, string url)
        {
            using Browser b = new(address);
            await b.SignInAsync(user);
            return (await b.GetAsync(url)).Html;
        }
        static string Menu(string html) => string.Join(", ",
            Regex.Matches(html, "class=\"nav-link[^>]*>([^<]+)</a>",
                RegexOptions.Singleline).Select(m => m.Groups[1].Value.Trim())
                .Where(item => item != "Dashboard"));   // Week 12's own check

        await ExpectAsync("My payslips: Amaka's own three, net ₦335,935.00 " +
            "each, no links to the pay runs", "3 True False",
            async () =>
            {
                string html = await PageAs("check.self", "/my-payslips");
                return $"{Rows(html)} {Text(html).Contains("₦335,935.00")} " +
                    html.Contains("href=\"/runs");
            });
        await ExpectAsync("An employee's home page IS their payslips",
            "/my-payslips",
            async () =>
            {
                using Browser b = new(address);
                await b.SignInAsync("check.self");
                return (await b.GetAsync("/")).Location;
            });
        await ExpectAsync("The menu shows what each may open",
            "Home, Employees | Home, Employees, Pay runs, Annual tax | " +
                "My payslips",
            async () => $"{Menu(await PageAs("check.hr", "/"))} | " +
                $"{Menu(await PageAs("check.pay", "/"))} | " +
                Menu(await PageAs("check.self", "/my-payslips")));
        await ExpectAsync("SF001 for HR: Edit, but no payslips in the page",
            "True False",
            async () =>
            {
                string html = await PageAs("check.hr", "/employees/SF001");
                return $"{html.Contains("/employees/SF001/edit")} " +
                    html.Contains("id=\"payslips\"");
            });
        await ExpectAsync("SF001 for Payroll: payslips, but no Edit",
            "False True",
            async () =>
            {
                string html = await PageAs("check.pay", "/employees/SF001");
                return $"{html.Contains("/employees/SF001/edit")} " +
                    html.Contains("id=\"payslips\"");
            });
    }

    // ---- sessions ----

    private static async Task SignOutAsync(string address)
    {
        using Browser b = new(address);
        await b.SignInAsync("check.pay");
        await ExpectAsync("Signing out is a POST: a link cannot do it", true,
            async () => b.IsSignedIn
                && (await b.GetAsync("/account/sign-out")).Status is 404 or 405
                && b.IsSignedIn);
        await ExpectAsync("Every page has a sign-out form with its token",
            "/account/sign-out True",
            async () =>
            {
                string form = Regex.Match((await b.GetAsync("/runs")).Html,
                    "<form[^>]*id=\"signed-in\".*?</form>",
                    RegexOptions.Singleline).Value;
                return $"{Attribute(form, "form", "action")} " +
                    form.Contains("__RequestVerificationToken");
            });
        await ExpectAsync("A signed-in page is not stored: Back shows nothing",
            true, async () => (await b.CacheControlAsync("/runs"))
                .Contains("no-store"));
        await ExpectAsync("Sign out: 302 to sign-in, the cookie is gone",
            "302 /account/sign-in False You have signed out",
            async () =>
            {
                (int status, _, string? to) = await b.PostAsync(
                    "/account/sign-out", [], tokenFrom: "/runs");
                string next = (await b.GetAsync("/account/sign-in")).Html;
                return $"{status} {to} {b.IsSignedIn} " + Text(Regex.Match(
                    next, "id=\"message\">(.*?)<").Groups[1].Value);
            });
        await ExpectAsync("...and the pay runs ask for a sign-in again", 302,
            async () => (await b.GetAsync("/runs")).Status);
    }

    private static async Task SessionsAsync(string address, MovableClock clock,
        string connectionString)
    {
        await ExpectAsync("Thirty minutes without a click ends the session",
            "200 302",
            async () =>
            {
                using Browser b = new(address);
                await b.SignInAsync("check.pay");
                int before = (await b.GetAsync("/runs")).Status;
                clock.Move(TimeSpan.FromMinutes(31));
                return $"{before} {(await b.GetAsync("/runs")).Status}";
            });
        await ExpectAsync("Using it keeps it: 3 x 20 minutes", "200 200 200",
            async () =>
            {
                using Browser b = new(address);
                await b.SignInAsync("check.pay");
                List<int> answers = [];
                for (int i = 0; i < 3; i++)
                {
                    clock.Move(TimeSpan.FromMinutes(20));
                    answers.Add((await b.GetAsync("/runs")).Status);
                }
                return string.Join(' ', answers);
            });
        await ExpectAsync("Account removed: the old cookie works 4 more " +
            "minutes at most, then the session ends", "200 302 False",
            async () =>
            {
                using Browser b = new(address);
                await b.SignInAsync("check.gone");
                await AccountServiceAsync(connectionString,
                    s => s.RemoveAsync("check.gone"));
                clock.Move(TimeSpan.FromMinutes(4));
                int soon = (await b.GetAsync("/runs")).Status;
                clock.Move(TimeSpan.FromMinutes(2));
                int later = (await b.GetAsync("/runs")).Status;
                return $"{soon} {later} {b.IsSignedIn}";
            });
        await ExpectAsync("Moved from Payroll to HR: the cookie follows " +
            "within 5 minutes", "yes no | no yes",
            async () =>
            {
                using Browser b = new(address);
                await b.SignInAsync("check.moved");
                async Task<string> May() => string.Join(' ',
                    (await b.GetAsync("/runs")).Status == 200 ? "yes" : "no",
                    (await b.GetAsync("/employees/new")).Status == 200
                        ? "yes" : "no");
                string before = await May();
                await MoveToHrAsync(connectionString, "check.moved");
                clock.Move(TimeSpan.FromMinutes(6));
                return $"{before} | {await May()}";
            });
    }

    // Changes the role in the database, as an administrator would
    private static async Task MoveToHrAsync(string connectionString,
        string userName)
    {
        await using AccountsDbContext db = new(
            AccountsDbContext.Options(connectionString));
        string id = await db.Users.Where(u => u.UserName == userName)
            .Select(u => u.Id).SingleAsync();
        await db.UserRoles.Where(r => r.UserId == id).ExecuteDeleteAsync();
        db.UserRoles.Add(new() { UserId = id, RoleId = "1" });
        await db.SaveChangesAsync();
    }

    // Earlier weeks: a check of your own about signing in (MySignInCheckAsync)
    private static async Task MySignInCheckAsync(string connectionString)
    {
        WebApplication app = await StartMvcAsync(Settings(connectionString),
            _ => { });
        try
        {
            using Browser b = new(Address(app));
            await b.SignInAsync("check.self");
            await ExpectAsync("MySignInCheck: an employee cannot open a " +
                "colleague's page by typing its address", "/account/denied",
                async () => Regex.Match((await b.GetAsync("/employees/SF002"))
                    .Location ?? "", "/account/denied").Value);
        }
        finally
        {
            await app.StopAsync();
            await app.DisposeAsync();
        }
    }

    // ---- helpers ----

    // The error for the whole form (the validation summary's first line)
    private static string FormError(string html) => Text(Regex.Match(html,
        "validation-summary-errors.*?<li>(.*?)</li>",
        RegexOptions.Singleline).Groups[1].Value);

    private static string SignedInName(string html) => Text(Regex.Match(html,
        "id=\"signed-in\".*?<span[^>]*>(.*?)</span>",
        RegexOptions.Singleline).Groups[1].Value);

    private sealed class MovableClock : TimeProvider
    {
        private TimeSpan _offset;

        public override DateTimeOffset GetUtcNow() =>
            DateTimeOffset.UtcNow + _offset;

        public void Move(TimeSpan by) => _offset += by;
    }

    // Weeks 9 and 10 are about pages and forms, not about who asks: their
    // checks run as someone who may do everything, without a cookie
    private sealed class EveryRole : AuthenticationHandler<
        AuthenticationSchemeOptions>
    {
        public const string Scheme_ = "EveryRole";

        public EveryRole(IOptionsMonitor<AuthenticationSchemeOptions> options,
            ILoggerFactory logger, UrlEncoder encoder)
            : base(options, logger, encoder)
        {
        }

        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            ClaimsIdentity all = new([new("sub", "0"), new("name", "checks"),
                new("role", "HR"), new("role", "Payroll")], Scheme_, "name",
                "role");
            return Task.FromResult(AuthenticateResult.Success(
                new AuthenticationTicket(new ClaimsPrincipal(all), Scheme_)));
        }

        public static void Use(IServiceCollection services)
        {
            services.AddAuthentication()
                .AddScheme<AuthenticationSchemeOptions, EveryRole>(Scheme_,
                    _ => { });
            services.PostConfigure<AuthenticationOptions>(
                o => o.DefaultScheme = Scheme_);
        }
    }

    // A browser that keeps its cookies by hand, so the checks can look at
    // them - and that sends a Secure cookie over http to 127.0.0.1, which a
    // real browser would not
    private sealed class Browser : IDisposable
    {
        private readonly HttpClient _http;
        private readonly Dictionary<string, string> _cookies = [];

        public Browser(string address)
        {
            _http = new HttpClient(new HttpClientHandler
            {
                UseCookies = false,
                AllowAutoRedirect = false,
            })
            { BaseAddress = new(address) };
        }

        public bool IsSignedIn => _cookies.ContainsKey("payroll.signin");

        // "path=/; secure; samesite=lax; httponly", in lower case
        public string SignInAttributes { get; private set; } = "";

        public void SetCookie(string name, string value) =>
            _cookies[name] = value;

        public Task<(int Status, string Html, string? Location)> SignInAsync(
            string user) => PostAsync("/account/sign-in",
                [("UserName", user), ("Password", Password)]);

        public Task<(int Status, string Html, string? Location)> GetAsync(
            string url) => SendAsync(new(HttpMethod.Get, url));

        public async Task<string> CacheControlAsync(string url)
        {
            using HttpRequestMessage request = new(HttpMethod.Get, url);
            AddCookies(request);
            using HttpResponseMessage r = await _http.SendAsync(request);
            return r.Headers.CacheControl?.ToString() ?? "";
        }

        // Week 12: a request as our scripts make it, with the header that
        // says so
        public Task<(int Status, string Html, string? Location)> ScriptAsync(
            string url) => SendAsync(FromScript(new(HttpMethod.Get, url)));

        // Week 14: a POST without a form, the token in a header
        public async Task<int> PostScriptAsync(string url, string? token)
        {
            HttpRequestMessage m = FromScript(new(HttpMethod.Post, url));
            if (token is not null)
            {
                m.Headers.Add("RequestVerificationToken", token);
            }
            return (await SendAsync(m)).Status;
        }

        // A form with whatever token we like
        public async Task<(int Status, string Html)> PostWithTokenAsync(
            string url, string token)
        {
            HttpRequestMessage m = new(HttpMethod.Post, url)
            {
                Content = new FormUrlEncodedContent(
                    new Dictionary<string, string>
                    {
                        ["__RequestVerificationToken"] = token,
                    }),
            };
            (int status, string html, _) = await SendAsync(m);
            return (status, html);
        }

        private static HttpRequestMessage FromScript(HttpRequestMessage m)
        {
            m.Headers.Add("X-Requested-With", "XMLHttpRequest");
            return m;
        }

        // Opens the form first, for its token - or takes the token from
        // another page (the sign-out form is on every page)
        public async Task<(int Status, string Html, string? Location)>
            PostAsync(
                string url,
                IEnumerable<(string Name, string Value)> fields,
                bool withToken = true,
                string? tokenFrom = null)
        {
            List<KeyValuePair<string, string>> form = fields
                .Select(f => new KeyValuePair<string, string>(f.Name, f.Value))
                .ToList();
            if (withToken)
            {
                string page = (await GetAsync(tokenFrom ?? url)).Html;
                form.Add(new("__RequestVerificationToken", Regex.Match(page,
                    "name=\"__RequestVerificationToken\" type=\"hidden\" " +
                    "value=\"([^\"]+)\"").Groups[1].Value));
            }
            return await SendAsync(new(HttpMethod.Post, url)
            {
                Content = new FormUrlEncodedContent(form),
            });
        }

        // Week 13: a form with a file in it, as a browser posts it. No file
        // name: the file box was left empty.
        public async Task<(int Status, string Html, string? Location)>
            UploadAsync(string url, string kind, string? fileName,
                byte[] bytes, bool withToken = true)
        {
            MultipartFormDataContent form = new()
            {
                { new StringContent(kind), "Kind" },
            };
            if (fileName is not null)
            {
                ByteArrayContent file = new(bytes);
                // What the sender CLAIMS: always a PDF
                file.Headers.ContentType = new("application/pdf");
                form.Add(file, "File", fileName);
            }
            if (withToken)
            {
                form.Add(new StringContent(Regex.Match(
                    (await GetAsync(url)).Html,
                    "name=\"__RequestVerificationToken\" type=\"hidden\" " +
                    "value=\"([^\"]+)\"").Groups[1].Value),
                    "__RequestVerificationToken");
            }
            return await SendAsync(new(HttpMethod.Post, url)
            {
                Content = form,
            });
        }

        public async Task<Download> DownloadAsync(string url)
        {
            using HttpRequestMessage request = new(HttpMethod.Get, url);
            AddCookies(request);
            using HttpResponseMessage r = await _http.SendAsync(request);
            ContentDispositionHeaderValue? d =
                r.Content.Headers.ContentDisposition;
            return new Download((int)r.StatusCode,
                await r.Content.ReadAsByteArrayAsync(),
                r.Content.Headers.ContentType?.MediaType,
                d?.DispositionType, d?.FileName?.Trim('"'),
                r.Headers.TryGetValues("X-Content-Type-Options",
                    out IEnumerable<string>? sniff) ? sniff.First() : null,
                r.Headers.CacheControl?.NoStore == true);
        }

        private async Task<(int Status, string Html, string? Location)>
            SendAsync(HttpRequestMessage request)
        {
            using (request)
            {
                AddCookies(request);
                using HttpResponseMessage r = await _http.SendAsync(request);
                Keep(r);
                return ((int)r.StatusCode,
                    await r.Content.ReadAsStringAsync(),
                    r.Headers.Location?.OriginalString);
            }
        }

        private void AddCookies(HttpRequestMessage request)
        {
            if (_cookies.Count > 0)
            {
                request.Headers.Add("Cookie", string.Join("; ",
                    _cookies.Select(c => $"{c.Key}={c.Value}")));
            }
        }

        private void Keep(HttpResponseMessage r)
        {
            if (!r.Headers.TryGetValues("Set-Cookie",
                out IEnumerable<string>? set))
            {
                return;
            }
            foreach (string cookie in set)
            {
                string[] parts = cookie.Split(';', 2);
                string[] pair = parts[0].Split('=', 2);
                if (pair[1].Length == 0)
                {
                    _cookies.Remove(pair[0]);   // an empty value: deleted
                    continue;
                }
                _cookies[pair[0]] = pair[1];
                if (pair[0] == "payroll.signin")
                {
                    SignInAttributes = parts[1].ToLowerInvariant();
                }
            }
        }

        public void Dispose() => _http.Dispose();
    }
}
