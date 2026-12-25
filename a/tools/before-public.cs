// Before a repository becomes public: is there something in it that nobody
// may see? This program reads EVERY version of every file, in all branches.
// Deleted last month is still there: Git forgets nothing.
//   dotnet run tools/before-public.cs
// It only looks. It never prints a password, only where it is.
using System.Diagnostics;
using System.Text.RegularExpressions;

Rule[] rules =
[
    // in a connection string or an .env file: Password=...
    new("a password", new(@"(password|pwd)=(?<v>[^;""'\s\\,)]{8,})",
        RegexOptions.IgnoreCase)),
    // in JSON, YAML or C#: "Password": "..."
    new("a password",
        new(@"(password|pwd)[""']?\s*[:=]\s*[""'](?<v>[^""'\s]{8,})[""']",
        RegexOptions.IgnoreCase)),
    new("a signing key",
        new(@"signingkey[""']?\s*[:=]\s*[""']?(?<v>[^""',\s]{16,})",
        RegexOptions.IgnoreCase)),
    new("a private key", new(@"(?<v>-----BEGIN [A-Z ]*PRIVATE KEY-----)")),
    new("an access token",
        new(@"(?<v>gh[opsu]_\w{30,}|github_pat_\w{30,}|AKIA[0-9A-Z]{16})")),
    new("an e-mail address of a real person?",
        new(@"(?<v>\b[\w.+-]+@(gmail|yahoo|outlook|hotmail|icloud)\.\w+)",
        RegexOptions.IgnoreCase)),
];
// Files that never belong in a repository, whatever is inside
Regex badFile = new(@"(^|/)(\.env|secrets\.json|[^/]+\.(pfx|bak|mdf|key))$",
    RegexOptions.IgnoreCase);
// Not secrets: "put yours here", and values that come from outside
Regex harmless = new(@"^(your|<|\$|\{|%|\.\.\.|\*)", RegexOptions.IgnoreCase);

if (!Directory.Exists(".git"))
{
    Console.WriteLine("Run this in the top folder of your repository");
    return 2;
}

List<Finding> found = [];
SortedSet<string> authors = [];
string commit = "", file = "";
int versions = 0;
ProcessStartInfo start = new("git", ["-c", "core.quotepath=off", "log",
    "--all", "-p", "-U0", "--no-color", "--no-ext-diff",
    "--format=@@commit %h %ae"])
{
    RedirectStandardOutput = true,
    StandardOutputEncoding = System.Text.Encoding.UTF8,
};
using (Process git = Process.Start(start)!)
{
    while (await git.StandardOutput.ReadLineAsync() is string line)
    {
        if (line.StartsWith("@@commit "))
        {
            string[] parts = line.Split(' ');
            (commit, versions) = (parts[1], versions + 1);
            authors.Add(parts[2]);
        }
        else if (line.StartsWith("+++ b/"))
        {
            file = line[6..].TrimEnd('\t');
            if (badFile.IsMatch(file))
            {
                found.Add(new(file, "this file", commit));
            }
        }
        else if (line.StartsWith('+'))
        {
            found.AddRange(rules
                .Where(r => r.Pattern.Matches(line)
                    .Any(m => !harmless.IsMatch(m.Groups["v"].Value)))
                .Select(r => new Finding(file, r.What, commit)));
        }
    }
    await git.WaitForExitAsync();
    if (git.ExitCode != 0)
    {
        Console.WriteLine("git could not read the history");
        return 2;
    }
}

Console.WriteLine($"{versions} commits read");
Console.WriteLine("Everybody will see these addresses in your commits:");
foreach (string author in authors)
{
    Console.WriteLine($"  {author}");
}
Console.WriteLine();
// The same line in ten commits is one problem: show the oldest
foreach (IGrouping<(string, string), Finding> same in
    found.GroupBy(f => (f.File, f.What)).OrderBy(g => g.Key))
{
    Console.WriteLine($"LOOK  {same.Key.Item1}: {same.Key.Item2}, " +
        $"since {same.Last().Commit}");
}
Console.WriteLine(found.Count == 0
    ? "Nothing suspicious. Still look through your files yourself."
    : "\nIs it real? Then CHANGE that password first. Deleting the line " +
      "is not enough.");
return found.Count == 0 ? 0 : 1;

record Rule(string What, Regex Pattern);
record Finding(string File, string What, string Commit);
