using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Payroll.Domain;

namespace Payroll.Data;

// The adapter behind the IAccountStore port (Week 11 Track A). Identity's
// UserManager does the hard parts: hashing passwords (PBKDF2, salted, many
// rounds), checking them, counting failures and locking the account.
internal sealed class IdentityAccountStore : IAccountStore
{
    private readonly UserManager<PayrollUser> _users;

    public IdentityAccountStore(UserManager<PayrollUser> users)
    {
        _users = users;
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

    public async Task<Account?> RemoveAsync(string userName)
    {
        PayrollUser? user = await _users.FindByNameAsync(userName);
        if (user is null)
        {
            return null;
        }
        Account account = await ToAccountAsync(user);
        await _users.DeleteAsync(user);
        return account;
    }

    // An administrator need not wait 15 minutes: end the lockout now
    public async Task<Account?> UnlockAsync(string userName)
    {
        PayrollUser? user = await _users.FindByNameAsync(userName);
        if (user is null)
        {
            return null;
        }
        await _users.SetLockoutEndDateAsync(user, null);
        await _users.ResetAccessFailedCountAsync(user);
        return await ToAccountAsync(user);
    }

    private async Task<Account> ToAccountAsync(PayrollUser user) =>
        new(user.Id, user.UserName!,
            [.. (await _users.GetRolesAsync(user)).Order()], user.StaffId);
}
