using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Logging;
using Payroll.Domain;

namespace Payroll.Hosting;

// Signing in, refreshing and signing out (Week 10 Track B), for any host.
// The web layer turns an Account into a JWT; the rules live here:
//   - a refresh token is 32 random bytes, sent once and stored only as a
//     SHA-256 hash;
//   - each refresh token works ONCE: using it gives a new pair (rotation);
//   - a used token that comes back has been stolen (or copied): every token
//     of that account is cancelled, so the thief and the owner both have to
//     sign in again.
public sealed class AccountService
{
    public const string SignInFailedCode = "signin.failed";
    public const string RefreshFailedCode = "refresh.invalid";
    public const string RoleCode = "account.role";
    public const string StaffIdCode = "account.staffId";

    public static readonly TimeSpan RefreshLifetime = TimeSpan.FromDays(7);

    private readonly IAccountStore _accounts;
    private readonly IEmployeeDirectory _directory;
    private readonly TimeProvider _clock;
    private readonly ILogger<AccountService> _logger;

    public AccountService(IAccountStore accounts, IEmployeeDirectory directory,
        TimeProvider clock, ILogger<AccountService> logger)
    {
        _accounts = accounts;
        _directory = directory;
        _clock = clock;
        _logger = logger;
    }

    public async Task<Result<SignedIn>> SignInAsync(string userName,
        string password)
    {
        Account? account = await _accounts.CheckPasswordAsync(userName,
            password);
        if (account is null)
        {
            // The same answer for a wrong password, an unknown user and a
            // locked account
            Log.SignInFailed(_logger);
            return Result<SignedIn>.Failure(SignInFailedCode,
                "Wrong user name or password");
        }
        Log.SignedIn(_logger, account.Id);
        return Result<SignedIn>.Success(await IssueAsync(account));
    }

    public async Task<Result<SignedIn>> RefreshAsync(string refreshToken)
    {
        string hash = Hash(refreshToken);
        DateTimeOffset now = _clock.GetUtcNow();
        RefreshTokenRecord? token = await _accounts.FindRefreshTokenAsync(hash);
        if (token is null || token.Expires <= now)
        {
            return RefreshFailed();
        }
        if (token.Revoked is not null
            || !await _accounts.RevokeRefreshTokenAsync(hash, now))
        {
            // Used before: someone has a copy. Sign the account out
            // everywhere.
            await _accounts.RevokeAllRefreshTokensAsync(token.AccountId, now);
            Log.RefreshTokenReused(_logger, token.AccountId);
            return RefreshFailed();
        }
        Account? account = await _accounts.FindAsync(token.AccountId);
        return account is null ? RefreshFailed()
            : Result<SignedIn>.Success(await IssueAsync(account));
    }

    // Signing out cancels the refresh token. (The access token still works
    // until it expires - which is why it lives only 15 minutes.)
    public async Task SignOutAsync(string refreshToken) =>
        await _accounts.RevokeRefreshTokenAsync(Hash(refreshToken),
            _clock.GetUtcNow());

    public Task<List<Account>> ListAsync() => _accounts.ListAsync();

    // Used by the console program: payroll users add ...
    public async Task<Result<Account>> AddAsync(string userName,
        string password, string role, string? staffId)
    {
        if (!PayrollRoles.All.Contains(role))
        {
            return Result<Account>.Failure(RoleCode,
                $"Role must be one of {string.Join(", ", PayrollRoles.All)}");
        }
        // An employee signs in to see their own payslips, so they must be
        // someone on the payroll; HR and Payroll staff are not linked
        if (role == PayrollRoles.Employee)
        {
            if (staffId is null || !StaffId.IsValid(staffId)
                || await _directory.FindAsync(staffId) is null)
            {
                return Result<Account>.Failure(StaffIdCode,
                    "An Employee account needs the staff id of someone on " +
                    "the payroll");
            }
        }
        else if (staffId is not null)
        {
            return Result<Account>.Failure(StaffIdCode,
                "Only Employee accounts have a staff id");
        }
        Result<Account> added = await _accounts.AddAsync(userName, password,
            role, staffId);
        if (added.IsSuccess)
        {
            Log.AccountAdded(_logger, added.Value.Id, role);
        }
        return added;
    }

    private async Task<SignedIn> IssueAsync(Account account)
    {
        // 32 bytes from the operating system's secure random generator
        string token = Convert.ToBase64String(
            RandomNumberGenerator.GetBytes(32))
            .TrimEnd('=').Replace('+', '-').Replace('/', '_');
        DateTimeOffset expires = _clock.GetUtcNow() + RefreshLifetime;
        await _accounts.SaveRefreshTokenAsync(account.Id, Hash(token),
            expires);
        return new SignedIn(account, token, expires);
    }

    public static string Hash(string token) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    private static Result<SignedIn> RefreshFailed() =>
        Result<SignedIn>.Failure(RefreshFailedCode,
            "The refresh token is not valid: sign in again");
}

// A successful sign-in or refresh: who, and the NEW refresh token (shown to
// the caller once; only its hash is kept)
public sealed record SignedIn(Account Account, string RefreshToken,
    DateTimeOffset RefreshExpires);
