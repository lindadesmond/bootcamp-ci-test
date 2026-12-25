using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Payroll.Domain;

namespace Payroll.Data;

// The adapter behind the IAccountStore port (Week 10 Track B). Identity's
// UserManager does the hard parts: hashing passwords (PBKDF2, salted, many
// rounds), checking them, counting failures and locking the account.
internal sealed class IdentityAccountStore : IAccountStore
{
    private readonly UserManager<PayrollUser> _users;
    private readonly AccountsDbContext _db;

    public IdentityAccountStore(UserManager<PayrollUser> users,
        AccountsDbContext db)
    {
        _users = users;
        _db = db;
    }

    public async Task<Account?> CheckPasswordAsync(string userName,
        string password)
    {
        PayrollUser? user = await _users.FindByNameAsync(userName);
        if (user is null || await _users.IsLockedOutAsync(user))
        {
            return null;
        }
        if (!await _users.CheckPasswordAsync(user, password))
        {
            // One more failure; the fifth in a row locks the account
            await _users.AccessFailedAsync(user);
            return null;
        }
        await _users.ResetAccessFailedCountAsync(user);
        return await ToAccountAsync(user);
    }

    public async Task<Account?> FindAsync(string accountId) =>
        await _users.FindByIdAsync(accountId) is PayrollUser user
            ? await ToAccountAsync(user)
            : null;

    public async Task<List<Account>> ListAsync()
    {
        List<Account> accounts = [];
        foreach (PayrollUser user in await _users.Users
            .OrderBy(u => u.UserName).ToListAsync())
        {
            accounts.Add(await ToAccountAsync(user));
        }
        return accounts;
    }

    public async Task<Result<Account>> AddAsync(string userName,
        string password, string role, string? staffId)
    {
        PayrollUser user = new() { UserName = userName, StaffId = staffId };
        // CreateAsync checks the password rules and the user name, then
        // stores the HASH of the password
        IdentityResult created = await _users.CreateAsync(user, password);
        if (!created.Succeeded)
        {
            return Result<Account>.Failure("account.refused", string.Join(
                " ", created.Errors.Select(e => e.Description)));
        }
        IdentityResult added = await _users.AddToRoleAsync(user, role);
        if (!added.Succeeded)
        {
            await _users.DeleteAsync(user);
            return Result<Account>.Failure("account.role", string.Join(
                " ", added.Errors.Select(e => e.Description)));
        }
        return Result<Account>.Success(await ToAccountAsync(user));
    }

    public async Task SaveRefreshTokenAsync(string accountId, string tokenHash,
        DateTimeOffset expires)
    {
        _db.RefreshTokens.Add(new RefreshTokenEntity
        {
            UserId = accountId,
            TokenHash = tokenHash,
            Created = DateTimeOffset.UtcNow,
            Expires = expires,
        });
        await _db.SaveChangesAsync();
    }

    public Task<RefreshTokenRecord?> FindRefreshTokenAsync(string tokenHash) =>
        _db.RefreshTokens.AsNoTracking()
            .Where(t => t.TokenHash == tokenHash)
            .Select(t => new RefreshTokenRecord(t.UserId, t.Expires, t.Revoked))
            .SingleOrDefaultAsync();

    // One UPDATE ... WHERE Revoked IS NULL: if two requests use the same
    // token at once, the database lets only one of them change the row
    public async Task<bool> RevokeRefreshTokenAsync(string tokenHash,
        DateTimeOffset when) =>
        await _db.RefreshTokens
            .Where(t => t.TokenHash == tokenHash && t.Revoked == null)
            .ExecuteUpdateAsync(set => set.SetProperty(t => t.Revoked, when))
        == 1;

    public Task RevokeAllRefreshTokensAsync(string accountId,
        DateTimeOffset when) =>
        _db.RefreshTokens
            .Where(t => t.UserId == accountId && t.Revoked == null)
            .ExecuteUpdateAsync(set => set.SetProperty(t => t.Revoked, when));

    private async Task<Account> ToAccountAsync(PayrollUser user) =>
        new(user.Id, user.UserName!,
            [.. (await _users.GetRolesAsync(user)).Order()], user.StaffId);
}
