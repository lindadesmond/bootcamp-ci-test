using Microsoft.Extensions.Options;

namespace Payroll.Web.Portal;

// The "Portal" section (Week 14): the web addresses whose pages may read our
// answers. Each installation has its own; none is a good answer too.
public sealed class PortalOptions
{
    public const string Section = "Portal";

    public string[] Origins { get; set; } = [];
}

// An origin that is written wrong never matches, and the browser's message
// does not say why. So the API refuses to start, and says it.
public sealed class PortalOptionsValidator : IValidateOptions<PortalOptions>
{
    public ValidateOptionsResult Validate(string? name, PortalOptions options)
    {
        List<string> problems = options.Origins
            .Select(o => (Origin: o, Problem: ProblemWith(o)))
            .Where(p => p.Problem is not null)
            .Select(p => $"Portal:Origins '{p.Origin}': {p.Problem}")
            .ToList();
        return problems.Count == 0
            ? ValidateOptionsResult.Success
            : ValidateOptionsResult.Fail(problems);
    }

    // Null: this is an origin, and one we want
    public static string? ProblemWith(string origin)
    {
        if (origin.Contains('*'))
        {
            return "name each portal; * is every site in the world";
        }
        if (!Uri.TryCreate(origin, UriKind.Absolute, out Uri? address)
            || address.Scheme is not ("http" or "https"))
        {
            return "must look like https://payroll.example.com";
        }
        // Browsers send scheme://host[:port], in small letters, nothing more
        string exact = address.GetLeftPart(UriPartial.Authority);
        if (exact != origin)
        {
            return $"write it as the browser sends it: {exact}";
        }
        return address.Scheme == "http" && !address.IsLoopback
            ? "must be https: tokens and pay go over this line"
            : null;
    }
}
