using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Payroll.Domain;
using Payroll.Hosting;

namespace Payroll.Mvc.Auth;

// A cookie is a copy: it still says "HR" after the account was removed or
// given another role. So every five minutes the account is looked up again:
// gone - the session ends; still there - the cookie gets its roles of NOW.
public sealed class PayrollCookieEvents : CookieAuthenticationEvents
{
    public static readonly TimeSpan RecheckAfter = TimeSpan.FromMinutes(5);

    private readonly AccountService _accounts;
    private readonly TimeProvider _clock;

    public PayrollCookieEvents(AccountService accounts, TimeProvider clock)
    {
        _accounts = accounts;
        _clock = clock;
    }

    // Called for every request that brings a valid cookie
    public override async Task ValidatePrincipal(
        CookieValidatePrincipalContext context)
    {
        if (_clock.GetUtcNow() - context.Properties.IssuedUtc < RecheckAfter)
        {
            return;     // checked a moment ago: do not ask the database
        }
        string? id = context.Principal?.FindFirstValue("sub");
        Account? account = id is null ? null : await _accounts.FindAsync(id);
        if (account is null)
        {
            context.RejectPrincipal();
            await context.HttpContext.SignOutAsync();
            return;
        }
        context.ReplacePrincipal(SignInCookie.PrincipalFor(account));
        context.ShouldRenew = true;     // send the new cookie
    }
}
