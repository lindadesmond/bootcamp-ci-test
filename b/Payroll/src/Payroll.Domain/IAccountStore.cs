namespace Payroll.Domain;

// A port (Week 10 Track B): the people who may SIGN IN, and the refresh
// tokens they hold. Not the same as the employees: an HR officer signs in
// but may not be on this payroll, and most employees never sign in.
// Payroll.Data answers it with ASP.NET Core Identity's tables.
public interface IAccountStore
{
    // The account, if the password is right and the account is not locked.
    // Every failure gives the same answer: a caller must not learn whether
    // the user name exists.
    Task<Account?> CheckPasswordAsync(string userName, string password);

    Task<Account?> FindAsync(string accountId);

    Task<List<Account>> ListAsync();

    // Fails with the password rules' own messages, or a taken user name
    Task<Result<Account>> AddAsync(string userName, string password,
        string role, string? staffId);

    // Refresh tokens are stored as a SHA-256 hash, never as themselves
    Task SaveRefreshTokenAsync(string accountId, string tokenHash,
        DateTimeOffset expires);

    Task<RefreshTokenRecord?> FindRefreshTokenAsync(string tokenHash);

    // Marks one token used. False if it was already used or revoked (two
    // refreshes racing each other): only one of them may win.
    Task<bool> RevokeRefreshTokenAsync(string tokenHash, DateTimeOffset when);

    // Every token the account holds: signs it out everywhere
    Task RevokeAllRefreshTokensAsync(string accountId, DateTimeOffset when);
}

// Who signed in: their roles, and (for an employee) their own staff id
public sealed record Account(string Id, string UserName,
    IReadOnlyList<string> Roles, string? StaffId);

public sealed record RefreshTokenRecord(string AccountId,
    DateTimeOffset Expires, DateTimeOffset? Revoked);
