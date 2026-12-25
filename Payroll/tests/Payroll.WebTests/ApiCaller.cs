using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Payroll.WebTests;

// Given: a program that calls the API. After signing in, it sends its token
// with every request.
public sealed class ApiCaller : IDisposable
{
    private readonly HttpClient _http;

    public ApiCaller(WebApplicationFactory<Program> app)
    {
        _http = app.CreateClient();
    }

    private static CancellationToken Stop =>
        TestContext.Current.CancellationToken;

    public Task<HttpResponseMessage> GetAsync(string url) =>
        _http.GetAsync(url, Stop);

    public Task<HttpResponseMessage> PostAsync(string url, object body) =>
        _http.PostAsJsonAsync(url, body, Stop);

    public Task<HttpResponseMessage> PutAsync(string url, object body) =>
        _http.PutAsJsonAsync(url, body, Stop);

    public Task<HttpResponseMessage> DeleteAsync(string url) =>
        _http.DeleteAsync(url, Stop);

    public async Task SignInAsync(string user, string password)
    {
        HttpResponseMessage answer = await PostAsync("/api/auth/sign-in",
            new { userName = user, password });
        Assert.Equal(HttpStatusCode.OK, answer.StatusCode);
        string token = (await JsonAsync(answer)).GetProperty("accessToken")
            .GetString()!;
        _http.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", token);
    }

    // The body as JSON: json.GetProperty("name").GetString()
    public static async Task<JsonElement> JsonAsync(
        HttpResponseMessage answer) =>
        await answer.Content.ReadFromJsonAsync<JsonElement>(Stop);

    // The "code" of a ProblemDetails answer
    public static async Task<string?> CodeAsync(HttpResponseMessage answer) =>
        (await JsonAsync(answer)).GetProperty("code").GetString();

    public void Dispose() => _http.Dispose();
}
