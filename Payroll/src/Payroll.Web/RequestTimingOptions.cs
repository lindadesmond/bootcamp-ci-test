using System.ComponentModel.DataAnnotations;
using Microsoft.Extensions.Options;

namespace Payroll.Web;

// The "RequestTiming" section: a request slower than this is logged as a
// warning. Read through IOptionsMonitor, so a change to appsettings.json
// takes effect without restarting.
public sealed class RequestTimingOptions
{
    public const string Section = "RequestTiming";

    [Range(0, 60_000)]
    public int SlowRequestMilliseconds { get; set; } = 500;
}

[OptionsValidator]
public sealed partial class RequestTimingOptionsValidator
    : IValidateOptions<RequestTimingOptions>
{
}
