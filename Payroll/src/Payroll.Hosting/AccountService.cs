using Microsoft.Extensions.Logging;
using Payroll.Domain;

namespace Payroll.Hosting;

// Accounts (Week 11 Track A), for any host: check a sign-in, look an
// account up again, add, remove and unlock. It knows nothing about cookies:
// Payroll.Mvc turns an Account into one.
public sealed class AccountService
{
    public const string SignInFailedCode = "signin.failed";
    public const string RoleCode = "account.role";
    public const string StaffIdCode = "account.staffId";
    public const string MissingCode = "account.missing";

    private readonly IAccountStore _accounts;
    private readonly IEmployeeDirectory _directory;
    private readonly ILogger<AccountService> _logger;

    public AccountService(IAccountStore accounts,
        IEmployeeDirectory directory, ILogger<AccountService> logger)
    {
        _accounts = accounts;
        _directory = directory;
        _logger = logger;
    }

    public async Task<Result<Account>> SignInAsync(string userName,
        string password)
    {
        Account? account = await _accounts.CheckPasswordAsync(userName,
            password);
        if (account is null)
        {
            // The same answer for a wrong password, an unknown user and a
            // locked account
            Log.SignInFailed(_logger);
            return Result<Account>.Failure(SignInFailedCode,
                "Wrong user name or password");
        }
        Log.SignedIn(_logger, account.Id);
        return Result<Account>.Success(account);
    }

    // Is the account still there, and with which roles NOW?
    public Task<Account?> FindAsync(string accountId) =>
        _accounts.FindAsync(accountId);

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

    public async Task<Result<Account>> RemoveAsync(string userName)
    {
        Account? removed = await _accounts.RemoveAsync(userName);
        if (removed is null)
        {
            return Missing(userName);
        }
        Log.AccountRemoved(_logger, removed.Id);
        return Result<Account>.Success(removed);
    }

    public async Task<Result<Account>> UnlockAsync(string userName)
    {
        Account? unlocked = await _accounts.UnlockAsync(userName);
        if (unlocked is null)
        {
            return Missing(userName);
        }
        Log.AccountUnlocked(_logger, unlocked.Id);
        return Result<Account>.Success(unlocked);
    }

    private static Result<Account> Missing(string userName) =>
        Result<Account>.Failure(MissingCode,
            $"There is no account '{userName}'");
}
