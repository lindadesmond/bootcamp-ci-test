using System.ComponentModel.DataAnnotations;
using Microsoft.Extensions.Options;

namespace Payroll.Hosting;

// The "Payroll" section of appsettings.json. Any value can be replaced by an
// environment variable (Payroll__Employer) without changing a file.
public sealed class PayrollOptions
{
    public const string Section = "Payroll";

    [Required]
    [StringLength(100)]
    public string Employer { get; set; } = "";

    // Week 4's file commands keep run history and bank files here
    [Required]
    public string HistoryFolder { get; set; } = "";

    // How many recent months the report and /api/runs show
    [Range(1, 36)]
    public int ReportMonths { get; set; } = 12;
}

// ConnectionStrings:Payroll. It holds a password, so it comes from
// dotnet user-secrets or an environment variable - never appsettings.json.
public sealed class DatabaseOptions
{
    public const string Section = "ConnectionStrings";

    [Required(ErrorMessage = "ConnectionStrings:Payroll is not set - see " +
        "the README: dotnet user-secrets set ...")]
    public string Payroll { get; set; } = "";
}

// The compiler writes these two classes from the attributes above: they
// check the options once, when the host starts (ValidateOnStart).
[OptionsValidator]
public sealed partial class PayrollOptionsValidator
    : IValidateOptions<PayrollOptions>
{
}

[OptionsValidator]
public sealed partial class DatabaseOptionsValidator
    : IValidateOptions<DatabaseOptions>
{
}
