using System.ComponentModel.DataAnnotations;
using Microsoft.Extensions.Options;
using Payroll.Domain;
using Payroll.Mail;

namespace Payroll.Hosting;

// The "Documents" section (Week 13): where uploaded files are kept. The
// path starts at the folder the program is run in.
public sealed class DocumentOptions
{
    public const string Section = "Documents";

    [Required]
    public string Folder { get; set; } = "data/documents";
}

[OptionsValidator]
public sealed partial class DocumentOptionsValidator
    : IValidateOptions<DocumentOptions>
{
}

// The "Mail" section has rules ACROSS settings, so its check is written by
// hand: a server that cannot work is refused when the program starts, not
// on payday.
public sealed class MailOptionsValidator : IValidateOptions<MailOptions>
{
    public ValidateOptionsResult Validate(string? name, MailOptions options)
    {
        List<string> problems = [];
        if (!EmailAddress.IsValid(options.From))
        {
            problems.Add("Mail:From must be an e-mail address");
        }
        if (options.Mode == MailMode.Smtp)
        {
            if (string.IsNullOrWhiteSpace(options.Host))
            {
                problems.Add("Mail:Host is needed when Mail:Mode is Smtp");
            }
            if (options.Security == MailSecurity.None
                && options.Host is not ("localhost" or "127.0.0.1"))
            {
                problems.Add("Mail:Security None is only for a server on " +
                    "this computer: payslips must travel encrypted");
            }
            if (!string.IsNullOrEmpty(options.UserName)
                && string.IsNullOrEmpty(options.Password))
            {
                problems.Add("Mail:Password is not set - see the README: " +
                    "dotnet user-secrets set ...");
            }
        }
        return problems.Count == 0
            ? ValidateOptionsResult.Success
            : ValidateOptionsResult.Fail(problems);
    }
}
