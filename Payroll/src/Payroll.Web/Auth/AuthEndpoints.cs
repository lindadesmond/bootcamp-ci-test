using System.Security.Claims;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.IdentityModel.JsonWebTokens;
using Payroll.Domain;
using Payroll.Hosting;
using Payroll.Web.Contracts;

namespace Payroll.Web.Auth;

// Week 10 Track B: getting tokens, and using them.
//   POST /api/auth/sign-in   user name + password -> access + refresh token
//   POST /api/auth/refresh   refresh token -> a NEW pair (the old one dies)
//   POST /api/auth/sign-out  refresh token -> cancelled (204)
//   GET  /api/auth/me        who the access token says you are
//   GET  /api/me/payslips[/{month}]   an employee's OWN payslips
public static class AuthEndpoints
{
    public static void MapAuth(this IEndpointRouteBuilder app)
    {
        RouteGroupBuilder auth = app.MapGroup("/api/auth").WithTags("Sign-in");
        // Nobody has a token yet when they sign in or refresh
        auth.MapPost("/sign-in", SignInAsync).AllowAnonymous()
            .WithSummary("Sign in: get an access token and a refresh token")
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized);
        auth.MapPost("/refresh", RefreshAsync).AllowAnonymous()
            .WithSummary("Swap a refresh token for a new pair")
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized);
        auth.MapPost("/sign-out", SignOutAsync).AllowAnonymous()
            .WithSummary("Cancel a refresh token");
        auth.MapGet("/me", WhoAmI)
            .WithSummary("Who the access token says you are");

        RouteGroupBuilder me = app.MapGroup("/api/me").WithTags("Sign-in")
            .RequireAuthorization(Policies.OwnPay);
        me.MapGet("/payslips", MyPayslipsAsync)
            .WithSummary("Your own payslips (Employee role)");
        me.MapGet("/payslips/{month}", MyPayslipAsync)
            .WithSummary("One of your own payslips (Employee role)")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound);
    }

    private static async Task<Results<Ok<TokenResponse>, ProblemHttpResult>>
        SignInAsync(SignInRequest request, AccountService accounts,
        TokenIssuer tokens)
    {
        Result<SignedIn> signedIn = await accounts.SignInAsync(
            request.UserName!, request.Password!);
        return signedIn.IsSuccess
            ? TypedResults.Ok(Answer(signedIn.Value, tokens))
            : Unauthorized(signedIn.Error!);
    }

    private static async Task<Results<Ok<TokenResponse>, ProblemHttpResult>>
        RefreshAsync(RefreshRequest request, AccountService accounts,
        TokenIssuer tokens)
    {
        Result<SignedIn> refreshed =
            await accounts.RefreshAsync(request.RefreshToken!);
        return refreshed.IsSuccess
            ? TypedResults.Ok(Answer(refreshed.Value, tokens))
            : Unauthorized(refreshed.Error!);
    }

    // 204 whether or not the token was valid: nothing to tell a caller
    private static async Task<NoContent> SignOutAsync(RefreshRequest request,
        AccountService accounts)
    {
        await accounts.SignOutAsync(request.RefreshToken!);
        return TypedResults.NoContent();
    }

    // The claims came from the token, checked by JwtBearer: no database
    private static Ok<WhoAmIResponse> WhoAmI(ClaimsPrincipal user) =>
        TypedResults.Ok(new WhoAmIResponse(
            user.FindFirstValue(JwtRegisteredClaimNames.Name)!,
            [.. user.FindAll("role").Select(c => c.Value)],
            user.FindFirstValue(PayrollRoles.StaffIdClaim)));

    // The staff id comes from the TOKEN, never from the URL: there is no
    // URL an employee can change to see someone else's pay
    private static async Task<Results<Ok<List<PayslipDto>>, ProblemHttpResult>>
        MyPayslipsAsync(ClaimsPrincipal user, EmployeeService employees)
    {
        Result<List<PayslipHistoryLine>> lines = await employees.PayslipsAsync(
            user.FindFirstValue(PayrollRoles.StaffIdClaim)!);
        return lines.IsSuccess
            ? TypedResults.Ok(lines.Value.Select(l => l.ToDto()).ToList())
            : EmployeeEndpoints.Problem(lines.Error!);
    }

    private static async Task<Results<Ok<PayslipDto>, ProblemHttpResult>>
        MyPayslipAsync(string month, ClaimsPrincipal user,
        EmployeeService employees)
    {
        Result<PayPeriod> period = PayPeriod.Parse(month);
        if (!period.IsSuccess)
        {
            return EmployeeEndpoints.Problem(period.Error!);
        }
        Result<PayslipHistoryLine> line = await employees.PayslipAsync(
            user.FindFirstValue(PayrollRoles.StaffIdClaim)!, period.Value);
        return line.IsSuccess ? TypedResults.Ok(line.Value.ToDto())
            : EmployeeEndpoints.Problem(line.Error!);
    }

    private static TokenResponse Answer(SignedIn signedIn, TokenIssuer tokens)
    {
        AccessToken access = tokens.Create(signedIn.Account);
        return new TokenResponse(access.Token, "Bearer",
            access.ExpiresInSeconds, signedIn.RefreshToken,
            signedIn.RefreshExpires);
    }

    private static ProblemHttpResult Unauthorized(Error error) =>
        TypedResults.Problem(statusCode: StatusCodes.Status401Unauthorized,
            title: error.Message, extensions: new Dictionary<string, object?>
            {
                ["code"] = error.Code,
            });
}
