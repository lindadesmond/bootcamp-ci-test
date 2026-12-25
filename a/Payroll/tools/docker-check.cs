// Is the Docker set-up right? First start it, in another terminal:
//   docker compose up --build
// then, in the Payroll folder:
//   dotnet run tools/docker-check.cs
// Ten questions. It only looks: nothing is changed.
using System.Diagnostics;
using System.Text.Json;

if (!File.Exists("compose.yaml") || !File.Exists(".env"))
{
    Console.WriteLine("Run this in the Payroll folder, with your " +
        "compose.yaml and your .env in it");
    return 2;
}
bool mvc = Directory.Exists("src/Payroll.Mvc");   // Track A; else Track B
int passed = 0;
int failed = 0;

string[] secrets = [.. File.ReadAllLines(".env")
    .Where(l => l.StartsWith("SA_PASSWORD=") || l.StartsWith("JWT_KEY="))
    .Select(l => l[(l.IndexOf('=') + 1)..].Trim())
    .Where(v => v.Length > 0)];

JsonElement? web = Container("web");
JsonElement? db = Container("db");
JsonElement? cli = Container("cli");

// ---- TODO 11: the image ----
string image = web?.GetProperty("Image").GetString() ?? "";
Check("Git and Docker both leave .env out", Lines(".gitignore")
    .Contains(".env") && Lines(".dockerignore").Contains(".env"));
Check("The web app does not run as root", image != ""
    && Text(Inspect(image), "Config", "User") is not ("" or "0" or "root"));
Check("No SDK in the image: it only runs the app", web is not null
    && Docker("compose", "exec", "-T", "web", "dotnet", "--list-sdks")
        .Trim() == "");
Check("No secret in the image: every layer can be read", image != ""
    && secrets.Length > 0 && !secrets.Any(
        (Docker("history", "--no-trunc", image) + Inspect(image)).Contains));

// ---- TODO 12: the system ----
Check("The database says that it is healthy",
    Text(db, "State", "Health", "Status") == "healthy");
Check("Its data is on a volume", db?.GetProperty("Mounts").EnumerateArray()
    .Any(m => Text(m, "Type") == "volume"
        && Text(m, "Destination") == "/var/opt/mssql") == true);
Check("Nobody outside can reach the database",
    db is not null && Published(db.Value).Count == 0);
Check("The migrations ran, and that program has stopped",
    Text(cli, "State", "Status") == "exited"
    && Text(cli, "State", "ExitCode") == "0");
Check("The web app listens on this computer only", web is not null
    && Published(web.Value) is { Count: > 0 } ports
    && ports.All(p => p.StartsWith("127.0.0.1:")));
string address = "http://localhost:8080" +
    (mvc ? "/account/sign-in" : "/health");
Check($"{address} answers", await AnswersAsync(address));

Console.WriteLine();
Console.WriteLine($"{passed} passed, {failed} failed");
return failed == 0 ? 0 : 1;

void Check(string what, bool ok)
{
    Console.WriteLine($"{(ok ? "ok  " : "FAIL")}  {what}");
    passed += ok ? 1 : 0;
    failed += ok ? 0 : 1;
}

static async Task<bool> AnswersAsync(string address)
{
    using HttpClient http = new() { Timeout = TimeSpan.FromSeconds(10) };
    try
    {
        return (await http.GetAsync(address)).IsSuccessStatusCode;
    }
    catch (Exception ex) when (ex is HttpRequestException
        or TaskCanceledException)
    {
        return false;
    }
}

// The container of a service in compose.yaml, stopped ones too
static JsonElement? Container(string service)
{
    string id = Docker("compose", "ps", "-a", "-q", service).Trim();
    return id == "" ? null : Inspect(id.Split('\n')[0].Trim());
}

static JsonElement Inspect(string id) =>
    JsonDocument.Parse(Docker("inspect", id)).RootElement[0];

static List<string> Published(JsonElement container) =>
    container.GetProperty("NetworkSettings").GetProperty("Ports")
        .EnumerateObject()
        .Where(p => p.Value.ValueKind == JsonValueKind.Array)
        .SelectMany(p => p.Value.EnumerateArray())
        .Select(b => $"{Text(b, "HostIp")}:{Text(b, "HostPort")}")
        .ToList();

// Text(db, "State", "Health", "Status"); "" when there is no such thing
static string Text(JsonElement? json, params string[] path)
{
    foreach (string name in path)
    {
        if (json is not { ValueKind: JsonValueKind.Object } here
            || !here.TryGetProperty(name, out JsonElement next))
        {
            return "";
        }
        json = next;
    }
    return json?.ToString() ?? "";
}

static string[] Lines(string file) => File.Exists(file)
    ? [.. File.ReadAllLines(file).Select(l => l.Trim())] : [];

static string Docker(params string[] args)
{
    ProcessStartInfo start = new("docker", args)
    {
        RedirectStandardOutput = true,
        RedirectStandardError = true,
    };
    using Process process = Process.Start(start)!;
    Task<string> errors = process.StandardError.ReadToEndAsync();
    string output = process.StandardOutput.ReadToEnd();
    process.WaitForExit();
    return output;
}
