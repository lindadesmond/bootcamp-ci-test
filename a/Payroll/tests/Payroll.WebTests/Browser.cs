using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Payroll.WebTests;

// Given: what a browser does. It keeps cookies, and before it posts a form
// it opens the form, for the anti-forgery token inside.
public sealed partial class Browser : IDisposable
{
    private readonly HttpClient _http;

    public Browser(WebApplicationFactory<Program> app)
    {
        _http = app.CreateClient(new WebApplicationFactoryClientOptions
        {
            // Outside development our cookies travel over HTTPS only
            BaseAddress = new Uri("https://localhost"),
            // We want to SEE a redirect, not follow it
            AllowAutoRedirect = false,
        });
    }

    public Task<HttpResponseMessage> GetAsync(string url) =>
        _http.GetAsync(url, TestContext.Current.CancellationToken);

    public async Task<string> ReadAsync(string url) =>
        await TextAsync(await GetAsync(url));

    public async Task<HttpResponseMessage> PostAsync(string url,
        params (string Name, string Value)[] fields)
    {
        string form = await ReadAsync(url);
        string token = Token().Match(form).Groups[1].Value;
        return await PostWithoutTokenAsync(url,
            [.. fields, ("__RequestVerificationToken", token)]);
    }

    public Task<HttpResponseMessage> PostWithoutTokenAsync(string url,
        params (string Name, string Value)[] fields) =>
        _http.PostAsync(url, new FormUrlEncodedContent(
            fields.ToDictionary(f => f.Name, f => f.Value)),
            TestContext.Current.CancellationToken);

    public async Task SignInAsync(string user, string password)
    {
        HttpResponseMessage answer = await PostAsync("/account/sign-in",
            ("UserName", user), ("Password", password));
        Assert.Equal(HttpStatusCode.Redirect, answer.StatusCode);
    }

    public static Task<string> TextAsync(HttpResponseMessage answer) =>
        answer.Content.ReadAsStringAsync(
            TestContext.Current.CancellationToken);

    public void Dispose() => _http.Dispose();

    [GeneratedRegex("name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"")]
    private static partial Regex Token();
}
