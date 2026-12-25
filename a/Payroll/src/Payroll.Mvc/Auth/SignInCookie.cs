using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.Cookies;
using Payroll.Domain;
using Payroll.Hosting;

namespace Payroll.Mvc.Auth;

// The sign-in cookie (Week 11). After a right password the server writes
// WHO you are (claims) into a cookie, encrypted and signed; the browser
// sends it back with every request, so nobody types a password twice.
public static class SignInCookie
{
    // Half an hour without a click ends the session
    public static readonly TimeSpan IdleTime = TimeSpan.FromMinutes(30);

    public static void AddPayrollCookie(this IServiceCollection services,
        IHostEnvironment environment)
    {
        services.AddScoped<PayrollCookieEvents>();
        services.AddAuthentication(
            CookieAuthenticationDefaults.AuthenticationScheme)
            .AddCookie(options =>
            {
                options.Cookie.Name = "payroll.signin";
                // JavaScript cannot read it (a stolen cookie = a session)
                options.Cookie.HttpOnly = true;
                // Another site's form does not send it
                options.Cookie.SameSite = SameSiteMode.Lax;
                // HTTPS only - except http://localhost while developing
                options.Cookie.SecurePolicy = environment.IsDevelopment()
                    ? CookieSecurePolicy.SameAsRequest
                    : CookieSecurePolicy.Always;
                options.ExpireTimeSpan = IdleTime;
                options.SlidingExpiration = true;   // each use renews it
                options.LoginPath = "/account/sign-in";
                options.AccessDeniedPath = "/account/denied";
                options.EventsType = typeof(PayrollCookieEvents);
            });
    }

    // The account as claims: what the cookie carries. The last two
    // arguments say which claim is the name and which are the roles, so
    // User.Identity.Name and User.IsInRole work.
    public static ClaimsPrincipal PrincipalFor(Account account)
    {
        List<Claim> claims =
        [
            new("sub", account.Id),
            new("name", account.UserName),
            .. account.Roles.Select(role => new Claim("role", role)),
        ];
        if (account.StaffId is not null)
        {
            claims.Add(new Claim(PayrollRoles.StaffIdClaim, account.StaffId));
        }
        return new ClaimsPrincipal(new ClaimsIdentity(claims,
            CookieAuthenticationDefaults.AuthenticationScheme,
            "name", "role"));
    }
}
