using System.ComponentModel.DataAnnotations;

namespace Payroll.Web.Contracts;

// Week 10 Track B: signing in, refreshing, signing out
public record SignInRequest(
    [Required, StringLength(50)] string? UserName,
    [Required, StringLength(100)] string? Password);

public record RefreshRequest([Required] string? RefreshToken);

// What a sign-in or refresh answers. The access token goes in each request's
// Authorization header ("Bearer ..."); the refresh token is kept safe and
// sent only to /api/auth/refresh, to get a new pair.
public record TokenResponse(
    string AccessToken,
    string TokenType,
    int ExpiresIn,
    string RefreshToken,
    DateTimeOffset RefreshExpires);

public record WhoAmIResponse(string UserName, IReadOnlyList<string> Roles,
    string? StaffId);
