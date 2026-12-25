using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Payroll.Domain;
using Payroll.Hosting;
using Payroll.Mvc.Auth;
using Payroll.Mvc.Models;

namespace Payroll.Mvc.Controllers;

// Week 11 Track A - signing in and out.
//   /account/sign-in    GET the form, POST it
//   /account/sign-out   POST only: a link or an <img> cannot sign you out
//   /account/denied     signed in, but not allowed (403)
// There is no "register": accounts are added with the console program.
[Route("account")]
public class AccountController : Controller
{
    private readonly AccountService _accounts;

    public AccountController(AccountService accounts)
    {
        _accounts = accounts;
    }

    // returnUrl: the page the person wanted when they were sent here
    [AllowAnonymous]
    [HttpGet("sign-in")]
    public IActionResult SignIn(string? returnUrl)
    {
        ViewData["ReturnUrl"] = returnUrl;
        return View(new SignInForm());
    }

    [AllowAnonymous]
    [HttpPost("sign-in")]
    public async Task<IActionResult> SignIn(SignInForm form,
        string? returnUrl)
    {
        if (ModelState.IsValid)
        {
            Result<Account> found = await _accounts.SignInAsync(
                form.UserName!, form.Password!);
            if (found.IsSuccess)
            {
                // Writes the cookie into the answer
                await HttpContext.SignInAsync(
                    SignInCookie.PrincipalFor(found.Value));
                // Only an address in THIS app: a link such as
                // /account/sign-in?returnUrl=https://evil.example must not
                // send a person to a copy of our page after signing in
                return Url.IsLocalUrl(returnUrl)
                    ? LocalRedirect(returnUrl)
                    : RedirectToAction("Index", "Home");
            }
            // For the whole form, never "wrong password" next to a field:
            // that would say the user name exists
            ModelState.AddModelError("", found.Error!.Message);
        }
        ViewData["ReturnUrl"] = returnUrl;
        return View(form);
    }

    [HttpPost("sign-out")]
    public new async Task<IActionResult> SignOut()
    {
        await HttpContext.SignOutAsync();   // the browser drops the cookie
        TempData["Message"] = "You have signed out";
        return RedirectToAction(nameof(SignIn));
    }

    [AllowAnonymous]
    [HttpGet("denied")]
    public IActionResult Denied()
    {
        Response.StatusCode = StatusCodes.Status403Forbidden;
        return View();
    }
}
