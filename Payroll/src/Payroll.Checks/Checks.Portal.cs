using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Logging;
using Payroll.Web.Portal;

namespace Payroll.Checks;

// Known answers for Week 14 Track B: the API for a portal that lives on
// another address. The checks play the browser: they send an Origin header,
// and look at what a browser would look at.
public static partial class Checks
{
    private const string Portal = "https://portal.example.com";

    private static async Task Week14Async(string connectionString)
    {
        Section("Week 14: which portals may read our answers");
        OriginRules();
        await ExpectAsync("The API does not start with an origin that is wrong",
            true, async () => (await StartFailureAsync(Settings(
                connectionString, ("Portal:Origins:0", Portal + "/")),
                web: true)).Contains($"write it as the browser sends it: " +
                    Portal));
        LogCapture logs = new();
        WebApplication app = await StartWebAsync(Settings(connectionString,
            ("Portal:Origins:0", Portal)), logs);
        try
        {
            await CorsAsync(Address(app));
            Section("Week 14: when things go wrong");
            await UnavailableAsync(connectionString);
            await ClientErrorsAsync(Address(app), logs);
        }
        finally
        {
            await app.StopAsync();
            await app.DisposeAsync();
        }
    }

    private static void OriginRules()
    {
        string Ok(params string[] origins) => string.Join(' ',
            origins.Select(o => PortalOptionsValidator.ProblemWith(o) is null));
        Expect("Origins: https, or http on this computer", "True True True",
            () => Ok(Portal, "https://portal.example.com:8443",
                "http://localhost:4300"));
        Expect("...never * or a part of it", "False False",
            () => Ok("*", "https://*.example.com"));
        Expect("...no path, no / at the end, no capitals", "False False False",
            () => Ok(Portal + "/", Portal + "/payroll",
                "https://Portal.example.com"));
        Expect("...not http over the network, not a bare name", "False False",
            () => Ok("http://portal.example.com", "portal.example.com"));
    }

    // One header of an answer, or "(none)"
    private static string HeaderOf(HttpResponseMessage answer, string name) =>
        answer.Headers.TryGetValues(name, out IEnumerable<string>? values)
            ? string.Join(",", values) : "(none)";

    private static async Task<HttpResponseMessage> FromOriginAsync(
        string address, HttpMethod method, string path, string origin,
        params (string Name, string Value)[] headers)
    {
        using HttpClient http = new() { BaseAddress = new(address) };
        using HttpRequestMessage request = new(method, path);
        request.Headers.Add("Origin", origin);
        foreach ((string name, string value) in headers)
        {
            request.Headers.Add(name, value);
        }
        return await http.SendAsync(request);
    }

    private static async Task CorsAsync(string address)
    {
        const string allow = "Access-Control-Allow-Origin";
        Task<HttpResponseMessage> MayI(string method, string header,
            string origin = Portal) => FromOriginAsync(address,
                HttpMethod.Options, "/api/runs", origin,
                ("Access-Control-Request-Method", method),
                ("Access-Control-Request-Headers", header));

        await ExpectAsync("\"May I?\" from the portal: yes, without a token",
            $"204 {Portal}",
            async () =>
            {
                using HttpResponseMessage r =
                    await MayI("GET", "authorization");
                return $"{(int)r.StatusCode} {HeaderOf(r, allow)}";
            });
        await ExpectAsync("...with GET, POST, PUT; the three headers",
            "GET,POST,PUT | Authorization,Content-Type,X-Correlation-Id",
            async () =>
            {
                using HttpResponseMessage r =
                    await MayI("GET", "authorization");
                return HeaderOf(r, "Access-Control-Allow-Methods") + " | " +
                    HeaderOf(r, "Access-Control-Allow-Headers");
            });
        await ExpectAsync("From another site: no", "(none) (none)",
            async () =>
            {
                using HttpResponseMessage r = await MayI("GET",
                    "authorization", "https://portal.example.com.bad.example");
                using HttpResponseMessage r2 = await FromOriginAsync(address,
                    HttpMethod.Get, "/health", "http://portal.example.com");
                return $"{HeaderOf(r, allow)} {HeaderOf(r2, allow)}";
            });
        await ExpectAsync("The browser asks \"may I?\" once in ten minutes",
            "600", async () =>
            {
                using HttpResponseMessage r =
                    await MayI("GET", "authorization");
                return HeaderOf(r, "Access-Control-Max-Age");
            });
        await ExpectAsync("Never \"credentials\": the key is not a cookie",
            "(none)", async () =>
            {
                using HttpResponseMessage r =
                    await MayI("GET", "authorization");
                return HeaderOf(r, "Access-Control-Allow-Credentials");
            });
        await ExpectAsync("A 401, a 404 and a 400 can be read by the portal",
            $"401 {Portal} | 404 {Portal} | 400 {Portal}",
            async () =>
            {
                using HttpClient pay = await SignedInAsync(address,
                    "check.pay");
                string token = pay.DefaultRequestHeaders.Authorization!
                    .ToString();
                async Task<string> Ask(string path,
                    params (string, string)[] headers)
                {
                    using HttpResponseMessage r = await FromOriginAsync(
                        address, HttpMethod.Get, path, Portal, headers);
                    return $"{(int)r.StatusCode} {HeaderOf(r, allow)}";
                }

                return $"{await Ask("/api/runs")} | " +
                    $"{await Ask("/api/nowhere", ("Authorization", token))}" +
                    $" | {await Ask("/api/runs/march",
                        ("Authorization", token))}";
            });
        await ExpectAsync("The portal's scripts may read the reference",
            "X-Correlation-Id,Retry-After",
            async () =>
            {
                using HttpResponseMessage r = await FromOriginAsync(address,
                    HttpMethod.Get, "/api/runs", Portal);
                return HeaderOf(r, "Access-Control-Expose-Headers");
            });
    }

    // An API whose database is not there: port 1, where nobody listens
    private static async Task UnavailableAsync(string connectionString)
    {
        LogCapture logs = new();
        WebApplication app = await StartWebAsync(Settings(
            "Server=127.0.0.1,1;Database=x;User Id=x;Password=x;" +
            "Connect Timeout=2;TrustServerCertificate=True",
            ("Portal:Origins:0", Portal)), logs);
        try
        {
            using HttpClient http = new() { BaseAddress = new(Address(app)) };
            http.DefaultRequestHeaders.Add("Origin", Portal);
            using HttpResponseMessage r = await http.PostAsJsonAsync(
                "/api/auth/sign-in",
                new { userName = "check.pay", password = "any-password" });
            string body = await r.Content.ReadAsStringAsync();
            await ExpectAsync("No database: 503, a code, and when to try again",
                "503 payroll.unavailable 10",
                () =>
                {
                    using JsonDocument json = JsonDocument.Parse(body);
                    string? code = json.RootElement.TryGetProperty("code",
                        out JsonElement c) ? c.GetString() : "(no code)";
                    return Task.FromResult($"{(int)r.StatusCode} {code} " +
                        HeaderOf(r, "Retry-After"));
                });
            Expect("...which the portal can read, and which names no server",
                $"{Portal} False",
                () => HeaderOf(r, "Access-Control-Allow-Origin") + " " +
                    body.Contains("127.0.0.1"));
            Expect("...and one line for us", "301 Error",
                () => string.Join(' ', logs.Records
                    .Where(l => l.EventId is 301)
                    .Select(l => $"{l.EventId} {l.Level}")));
        }
        finally
        {
            await app.StopAsync();
            await app.DisposeAsync();
        }
    }

    private static async Task ClientErrorsAsync(string address,
        LogCapture logs)
    {
        const string path = "/api/client-errors";
        using HttpClient self = await SignedInAsync(address, "check.self");
        LogRecord? Last() =>
            logs.Records.LastOrDefault(r => r.EventId == 310);

        await ExpectAsync("The portal's mistake is one line in OUR log",
            "204 Warning The portal failed on /runs: x is undefined",
            async () =>
            {
                self.DefaultRequestHeaders.Remove("X-Correlation-Id");
                self.DefaultRequestHeaders.Add("X-Correlation-Id", "abc123");
                using HttpResponseMessage r = await self.PostAsJsonAsync(path,
                    new { message = "x is\nundefined", page = "/runs" });
                return $"{(int)r.StatusCode} {Last()?.Level} " +
                    Last()?.Message;
            });
        Expect("...with the reference that is on the person's screen", true,
            () => Last()?.Text.Contains("abc123") == true);
        await ExpectAsync("No message, or 301 characters: 400. 3 KB: 413",
            "400 400 413",
            async () =>
            {
                async Task<int> Send(object body)
                {
                    using HttpResponseMessage r =
                        await self.PostAsJsonAsync(path, body);
                    return (int)r.StatusCode;
                }

                return $"{await Send(new { page = "/runs" })} " +
                    $"{await Send(new { message = new string('x', 301),
                        page = "/runs" })} " +
                    await Send(new { message = new string('x', 3000),
                        page = "/runs" });
            });
        await ExpectAsync("A stranger may not write in our log", 401,
            async () =>
            {
                using HttpClient http = new() { BaseAddress = new(address) };
                using HttpResponseMessage r = await http.PostAsJsonAsync(path,
                    new { message = "hello", page = "/" });
                return (int)r.StatusCode;
            });
    }
}
