using System.Security.Claims;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Payroll.Domain;
using Payroll.Hosting;

namespace Payroll.Web.Auth;

// Makes the ACCESS token (Week 10 Track B): a JWT - three base64url parts,
// header.payload.signature. Anyone can READ the payload (do not put secrets
// in it); only someone with the signing key can MAKE one that passes.
public sealed class TokenIssuer
{
    private readonly JwtOptions _options;
    private readonly TimeProvider _clock;

    public TokenIssuer(IOptions<JwtOptions> options, TimeProvider clock)
    {
        _options = options.Value;
        _clock = clock;
    }

    public AccessToken Create(Account account)
    {
        DateTime now = _clock.GetUtcNow().UtcDateTime;
        DateTime expires = now.AddMinutes(_options.AccessTokenMinutes);

        // The claims: who (sub, name), what they may do (role), and for an
        // employee, whose payslips are theirs (staff_id)
        List<Claim> claims =
        [
            new(JwtRegisteredClaimNames.Sub, account.Id),
            new(JwtRegisteredClaimNames.Name, account.UserName),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
        ];
        claims.AddRange(account.Roles.Select(r => new Claim("role", r)));
        if (account.StaffId is not null)
        {
            claims.Add(new(PayrollRoles.StaffIdClaim, account.StaffId));
        }

        SecurityTokenDescriptor descriptor = new()
        {
            Issuer = _options.Issuer,
            Audience = _options.Audience,
            Subject = new ClaimsIdentity(claims),
            IssuedAt = now,
            NotBefore = now,
            Expires = expires,
            SigningCredentials = new SigningCredentials(_options.Key(),
                SecurityAlgorithms.HmacSha256),
        };
        string token = new JsonWebTokenHandler().CreateToken(descriptor);
        return new AccessToken(token, _options.AccessTokenMinutes * 60);
    }
}

public sealed record AccessToken(string Token, int ExpiresInSeconds);
