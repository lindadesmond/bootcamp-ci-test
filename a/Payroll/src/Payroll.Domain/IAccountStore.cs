namespace Payroll.Domain;

// A port (Week 11 Track A): the people who may SIGN IN. Not the same as the
// employees: an HR officer signs in but may not be on this payroll, and
// most employees never sign in. Payroll.Data answers it with ASP.NET Core
// Identity's tables.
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

    // The account that was removed or unlocked; null if there is none
    Task<Account?> RemoveAsync(string userName);

    Task<Account?> UnlockAsync(string userName);
}

// Who signed in: their roles, and (for an employee) their own staff id
public sealed record Account(string Id, string UserName,
    IReadOnlyList<string> Roles, string? StaffId);
