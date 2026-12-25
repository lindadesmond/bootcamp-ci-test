using System.ComponentModel.DataAnnotations;
using System.Text;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace Payroll.Web.Auth;

// The "Jwt" section (Week 10 Track B). Issuer and Audience go in every token
// and are checked on every request. The signing key is a SECRET: it is never
// in appsettings.json or Git - dotnet user-secrets on your computer, an
// environment variable (Jwt__SigningKey) or a key vault on a server.
public sealed class JwtOptions
{
    public const string Section = "Jwt";

    [Required]
    public string Issuer { get; set; } = "";

    [Required]
    public string Audience { get; set; } = "";

    // HMAC-SHA256 needs a key of at least 256 bits: 32 characters or more
    [Required, MinLength(32)]
    public string SigningKey { get; set; } = "";

    // Short-lived on purpose: a stolen access token works only this long
    [Range(1, 60)]
    public int AccessTokenMinutes { get; set; } = 15;

    public SymmetricSecurityKey Key() =>
        new(Encoding.UTF8.GetBytes(SigningKey));
}

[OptionsValidator]
public sealed partial class JwtOptionsValidator : IValidateOptions<JwtOptions>
{
}
