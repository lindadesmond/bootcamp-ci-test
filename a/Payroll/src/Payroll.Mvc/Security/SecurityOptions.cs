using System.ComponentModel.DataAnnotations;
using Microsoft.Extensions.Options;

namespace Payroll.Mvc.Security;

public enum CspMode
{
    ReportOnly,     // the browser tells us what it WOULD have stopped
    Enforce,        // the browser stops it, and tells us
}

// The "Security" section (Week 14)
public sealed class SecurityOptions
{
    public const string Section = "Security";

    // Forgetting the setting gives the safe answer
    [EnumDataType(typeof(CspMode))]
    public CspMode Csp { get; set; } = CspMode.Enforce;
}

[OptionsValidator]
public sealed partial class SecurityOptionsValidator
    : IValidateOptions<SecurityOptions>
{
}
