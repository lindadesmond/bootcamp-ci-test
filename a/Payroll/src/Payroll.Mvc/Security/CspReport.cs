using System.Text.Json;

namespace Payroll.Mvc.Security;

// What a browser posts when a page breaks the policy (Week 14):
//   { "csp-report": { "document-uri": "http://.../dashboard",
//                     "effective-directive": "style-src-attr",
//                     "blocked-uri": "inline", ... } }
// ANYBODY can post here, not only browsers. So only three short values are
// taken, and only characters that cannot fake a line in our log.
public sealed record CspReport(string Directive, string Blocked, string Page)
{
    // Null: not a report
    public static CspReport? Read(JsonDocument json)
    {
        if (json.RootElement.ValueKind != JsonValueKind.Object
            || !json.RootElement.TryGetProperty("csp-report",
                out JsonElement report)
            || report.ValueKind != JsonValueKind.Object)
        {
            return null;
        }
        string directive = Text(report, "effective-directive");
        if (directive.Length == 0)
        {
            directive = Text(report, "violated-directive");
        }
        return directive.Length == 0
            ? null
            : new CspReport(Clean(directive),
                Clean(Origin(Text(report, "blocked-uri"))),
                Clean(PathOnly(Text(report, "document-uri"))));
    }

    private static string Text(JsonElement report, string name) =>
        report.TryGetProperty(name, out JsonElement value)
            && value.ValueKind == JsonValueKind.String
            ? value.GetString()! : "";

    // "inline" and "eval" stay; an address is cut to where it came from
    private static string Origin(string blocked) =>
        Uri.TryCreate(blocked, UriKind.Absolute, out Uri? address)
            ? address.GetLeftPart(UriPartial.Authority) : blocked;

    // Without ?search=...: that may be somebody's name
    private static string PathOnly(string page) =>
        Uri.TryCreate(page, UriKind.Absolute, out Uri? address)
            ? address.AbsolutePath : "";

    private static string Clean(string text) => new([.. text
        .Where(c => char.IsAsciiLetterOrDigit(c) || "-/:._%".Contains(c))
        .Take(100)]);
}
