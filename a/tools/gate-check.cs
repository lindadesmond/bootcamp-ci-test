// Twelve questions about your gate. The answers come from GitHub, not from
// your computer: what counts is what is on main.
//   dotnet run tools/gate-check.cs                      your repository
//   dotnet run tools/gate-check.cs somebody/their-repo  another one
// It needs the GitHub CLI ("gh auth login"), and it only looks.
using System.Diagnostics;
using System.Text.Json;
using System.Text.RegularExpressions;

string repo = args is [string other] ? other
    : (await GhAsync("repo", "view", "--json", "nameWithOwner",
        "--jq", ".nameWithOwner"))?.Trim() ?? "";
if (repo == "")
{
    Console.WriteLine("No repository. Are you in its folder, and signed in " +
        "(gh auth status)?");
    return 2;
}
Console.WriteLine($"The gate of {repo}");
Console.WriteLine();

string ci = await FileAsync("ci.yml"), release = await FileAsync("release.yml");
string both = ci + "\n" + release;
JsonElement rules = await JsonAsync("api", $"repos/{repo}/rules/branches/main");
JsonElement merged = await JsonAsync("pr", "list", "-R", repo, "--state",
    "merged", "--limit", "1", "--json", "number,statusCheckRollup");
JsonElement red = await JsonAsync("run", "list", "-R", repo, "--workflow",
    "ci.yml", "--event", "pull_request", "--status", "failure",
    "--limit", "1", "--json", "databaseId");
JsonElement latest = await JsonAsync("release", "view", "-R", repo,
    "--json", "tagName,author,assets");

int passed = 0, failed = 0, unknown = 0;

Console.WriteLine("The workflow (TODOs 2 to 5)");
Ask("runs on every pull request", Has(ci, @"^\s+pull_request:"));
Ask("may read the repository, and nothing else",
    Has(ci, @"^permissions:\s*\n\s+contents: read\s*$")
    && !Has(ci, @"write-all|:\s*write\b"));
Ask("hides no failure", ci != "" && !Has(both,
    @"continue-on-error:\s*true|\|\|\s*(true|echo|:|exit 0)"));
Ask("contains no password", ci != "" && !Has(both,
    @"password\w*[""']?[ ]*[:=][ ]*[""']?[^\s""'$][^\s""']{3,}"));
Ask("tests the whole app on a real SQL Server",
    Has(ci, @"mssql/server") && Has(ci, @"Payroll\.WebTests"));

Console.WriteLine("The branch main (TODO 10)");
Ask("changes only through a pull request", Rule("pull_request") is not null);
Ask("needs the check \"gate\"", Rule("required_status_checks") is JsonElement
    need && need.GetProperty("parameters")
        .GetProperty("required_status_checks").EnumerateArray()
        .Any(c => c.GetProperty("context").GetString() == "gate"));
Ask("cannot be deleted or overwritten",
    Rule("deletion") is not null && Rule("non_fast_forward") is not null);
Ask("makes no exceptions, not even for you", await NoExceptionsAsync());

Console.WriteLine("Does it work? (TODOs 10 to 12)");
Ask("has stopped a red pull request", red.ValueKind == JsonValueKind.Array
    && red.GetArrayLength() > 0);
Ask("the last merged pull request was green",
    merged.ValueKind == JsonValueKind.Array && merged.GetArrayLength() > 0
    && merged[0].GetProperty("statusCheckRollup").EnumerateArray()
        .Any(c => Text(c, "name") == "gate"
            && Text(c, "conclusion") == "SUCCESS"));
Ask("a release, made by the pipeline, with checksums",
    latest.ValueKind == JsonValueKind.Object
    && Text(latest.GetProperty("author"), "login").Contains("github-actions")
    && latest.GetProperty("assets").EnumerateArray()
        .Select(a => Text(a, "name")).ToList() is var files
    && files.Any(f => f.StartsWith("payroll-web") && f.EndsWith(".zip"))
    && files.Contains("SHA256SUMS.txt"));

Console.WriteLine();
Console.WriteLine($"{passed} passed, {failed} failed" +
    (unknown > 0 ? $", {unknown} only the owner can see" : ""));
return failed == 0 ? 0 : 1;

// null: GitHub does not tell us
void Ask(string question, bool? answer)
{
    string mark = "?   ";
    if (answer is bool yes)
    {
        mark = yes ? "ok  " : "FAIL";
        (passed, failed) = yes ? (passed + 1, failed) : (passed, failed + 1);
    }
    else
    {
        unknown++;
    }
    Console.WriteLine($"  {mark}  {question}");
}

static bool Has(string text, string pattern) =>
    Regex.IsMatch(text, pattern,
        RegexOptions.Multiline | RegexOptions.IgnoreCase);

static string Text(JsonElement e, string name) =>
    e.TryGetProperty(name, out JsonElement v) ? v.ToString() : "";

JsonElement? Rule(string type) => rules.ValueKind != JsonValueKind.Array
    ? null
    : rules.EnumerateArray().Where(r => Text(r, "type") == type)
        .Select(r => (JsonElement?)r).FirstOrDefault();

// Only somebody who may change the rules sees who is excepted from them
async Task<bool?> NoExceptionsAsync()
{
    if ((Rule("required_status_checks") ?? Rule("pull_request"))
        is not JsonElement rule)
    {
        return false;
    }
    JsonElement set = await JsonAsync("api",
        $"repos/{repo}/rulesets/{Text(rule, "ruleset_id")}");
    return set.ValueKind == JsonValueKind.Object
        && set.TryGetProperty("bypass_actors", out JsonElement who)
        ? who.GetArrayLength() == 0 : null;
}

// A workflow as it is on main; without the comments
async Task<string> FileAsync(string name)
{
    string text = await GhAsync("api", "-H",
        "Accept: application/vnd.github.raw",
        $"repos/{repo}/contents/.github/workflows/{name}?ref=main") ?? "";
    return Regex.Replace(text.ReplaceLineEndings("\n"), @"(^|\s)#.*$", "",
        RegexOptions.Multiline);
}

static async Task<JsonElement> JsonAsync(params string[] words) =>
    await GhAsync(words) is { Length: > 0 } text
        ? JsonDocument.Parse(text).RootElement : default;

// null: gh said no (nothing there, or not allowed)
static async Task<string?> GhAsync(params string[] words)
{
    ProcessStartInfo start = new("gh", words)
    {
        RedirectStandardOutput = true,
        RedirectStandardError = true,
    };
    using Process gh = Process.Start(start)!;
    Task<string> errors = gh.StandardError.ReadToEndAsync();
    string output = await gh.StandardOutput.ReadToEndAsync();
    await errors;
    await gh.WaitForExitAsync();
    return gh.ExitCode == 0 ? output : null;
}
