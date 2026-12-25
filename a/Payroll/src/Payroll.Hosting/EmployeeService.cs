using Microsoft.Extensions.Logging;
using Payroll.Domain;

namespace Payroll.Hosting;

// The employee records for any host (Week 9): the API's endpoints call these
// methods and stay thin. Input is checked HERE, at the boundary into the
// application - a bad staff id never reaches the database - and so are the
// business rules (no changes to a month already paid). Expected problems come
// back as a failed Result with a code; the API turns the code into a status:
// 400, 404 or 409.
public sealed class EmployeeService
{
    // The error codes the hosts look for
    public const string BadIdCode = "employee.id";
    public const string MissingCode = "employee.missing";
    public const string ExistsCode = "employee.exists";
    public const string ExitedCode = "employee.exited";
    public const string PayCode = "employee.pay";
    public const string ExitDateCode = "employee.exitDate";
    public const string EmailCode = "employee.email";
    public const string DepartmentCode = "department.unknown";
    public const string PaidMonthCode = "month.paid";
    public const string PayslipMissingCode = "payslip.missing";

    private readonly IEmployeeDirectory _directory;
    private readonly IEmployeeRegistry _registry;
    private readonly IPayrollFigures _figures;
    private readonly ILogger<EmployeeService> _logger;

    public EmployeeService(IEmployeeDirectory directory,
        IEmployeeRegistry registry, IPayrollFigures figures,
        ILogger<EmployeeService> logger)
    {
        _directory = directory;
        _registry = registry;
        _figures = figures;
        _logger = logger;
    }

    // ---- reading ----

    // Every form and every list shows them; they hardly ever change
    public Task<IReadOnlyList<string>> DepartmentsAsync() =>
        _figures.DepartmentsAsync();

    public async Task<Result<Page<EmployeeSummary>>> SearchAsync(
        string? department, string? text, int page = 1,
        int pageSize = EmployeeSearch.DefaultPageSize,
        EmployeeSort sort = EmployeeSort.Name, bool descending = false,
        CancellationToken cancellationToken = default)
    {
        Result<EmployeeSearch> search = EmployeeSearch.Create(department, text,
            page, pageSize, sort, descending);
        if (!search.IsSuccess)
        {
            return Result<Page<EmployeeSummary>>.Failure(search.Error!);
        }
        return Result<Page<EmployeeSummary>>.Success(
            await _directory.SearchAsync(search.Value, cancellationToken));
    }

    // Everybody, whatever a search is showing (Week 12)
    public Task<int> CountAsync() => _figures.EmployeeCountAsync();

    public async Task<Result<EmployeeProfile>> FindAsync(string staffId)
    {
        if (!StaffId.IsValid(staffId))
        {
            return Result<EmployeeProfile>.Failure(BadId(staffId));
        }
        EmployeeProfile? profile = await _directory.FindAsync(staffId);
        return profile is null
            ? Result<EmployeeProfile>.Failure(Missing(staffId))
            : Result<EmployeeProfile>.Success(profile);
    }

    // A person's payslips; a failure if there is no such person (an empty
    // list means the person exists but has not been paid yet)
    public async Task<Result<List<PayslipHistoryLine>>> PayslipsAsync(
        string staffId)
    {
        Result<EmployeeProfile> found = await FindAsync(staffId);
        if (!found.IsSuccess)
        {
            return Result<List<PayslipHistoryLine>>.Failure(found.Error!);
        }
        return Result<List<PayslipHistoryLine>>.Success(
            await _directory.PayslipsAsync(staffId));
    }

    // One payslip: the person must exist and have been paid that month
    public async Task<Result<PayslipHistoryLine>> PayslipAsync(string staffId,
        PayPeriod period)
    {
        Result<List<PayslipHistoryLine>> all = await PayslipsAsync(staffId);
        if (!all.IsSuccess)
        {
            return Result<PayslipHistoryLine>.Failure(all.Error!);
        }
        PayslipHistoryLine? line = all.Value
            .SingleOrDefault(p => p.Month == period.Key);
        return line is null
            ? Result<PayslipHistoryLine>.Failure(PayslipMissingCode,
                $"{staffId} has no payslip for {period.Key}")
            : Result<PayslipHistoryLine>.Success(line);
    }

    // ---- changing ----

    public async Task<Result<EmployeeProfile>> AddAsync(NewEmployee employee)
    {
        if (!StaffId.IsValid(employee.StaffId))
        {
            return Result<EmployeeProfile>.Failure(BadId(employee.StaffId));
        }
        bool salaried = employee.Kind == "Salaried";
        if (salaried != (employee.Salary is not null)
            || salaried == (employee.DailyRate is not null))
        {
            return Result<EmployeeProfile>.Failure(PayCode,
                "salaried staff need a salary and no daily rate; casual " +
                "staff need a daily rate and no salary");
        }
        if (employee.Email is not null && !EmailAddress.IsValid(employee.Email))
        {
            return Result<EmployeeProfile>.Failure(BadEmail);
        }
        if (!await _registry.DepartmentExistsAsync(employee.Department))
        {
            return Result<EmployeeProfile>.Failure(
                UnknownDepartment(employee.Department));
        }
        if (await _registry.ExistsAsync(employee.StaffId))
        {
            return Result<EmployeeProfile>.Failure(ExistsCode,
                $"there is already an employee {employee.StaffId}");
        }
        if (await _registry.LastPaidDayAsync() is DateOnly paid
            && employee.HireDate <= paid)
        {
            return Result<EmployeeProfile>.Failure(PaidMonthCode,
                $"the hire date must be after {paid:yyyy-MM-dd}: that " +
                "month has already been paid");
        }
        await _registry.AddAsync(employee);
        _figures.ForgetStaff();     // one more than we remember
        Log.EmployeeAdded(_logger, employee.StaffId, employee.Kind,
            employee.Department);
        return await FindAsync(employee.StaffId);
    }

    public async Task<Result<EmployeeProfile>> UpdateAsync(string staffId,
        EmployeeChanges changes)
    {
        Result<EmployeeProfile> found = await StillHereAsync(staffId);
        if (!found.IsSuccess)
        {
            return found;
        }
        if (changes.Email is not null && !EmailAddress.IsValid(changes.Email))
        {
            return Result<EmployeeProfile>.Failure(BadEmail);
        }
        if (!await _registry.DepartmentExistsAsync(changes.Department))
        {
            return Result<EmployeeProfile>.Failure(
                UnknownDepartment(changes.Department));
        }
        await _registry.UpdateAsync(staffId, changes);
        Log.EmployeeUpdated(_logger, staffId);
        return await FindAsync(staffId);
    }

    // "Deleting" an employee: the record stays, with the last day worked
    public async Task<Result<EmployeeProfile>> ExitAsync(string staffId,
        DateOnly lastDay)
    {
        Result<EmployeeProfile> found = await StillHereAsync(staffId);
        if (!found.IsSuccess)
        {
            return found;
        }
        if (lastDay < found.Value.HireDate)
        {
            return Result<EmployeeProfile>.Failure(ExitDateCode,
                $"the last day cannot be before the hire date " +
                $"({found.Value.HireDate:yyyy-MM-dd})");
        }
        if (await _registry.LastPaidDayAsync() is DateOnly paid
            && lastDay <= paid)
        {
            return Result<EmployeeProfile>.Failure(PaidMonthCode,
                $"the last day must be after {paid:yyyy-MM-dd}: that month " +
                "has already been paid");
        }
        await _registry.RecordExitAsync(staffId, lastDay);
        Log.EmployeeExited(_logger, staffId, lastDay);
        return await FindAsync(staffId);
    }

    // The person exists and has not left
    private async Task<Result<EmployeeProfile>> StillHereAsync(string staffId)
    {
        Result<EmployeeProfile> found = await FindAsync(staffId);
        if (found.IsSuccess && found.Value.ExitDate is DateOnly left)
        {
            return Result<EmployeeProfile>.Failure(ExitedCode,
                $"{staffId} left on {left:yyyy-MM-dd}: the record can no " +
                "longer be changed");
        }
        return found;
    }

    // The address itself is not repeated: messages end up in logs
    private static readonly Error BadEmail = new(EmailCode,
        "that is not an e-mail address, like amaka@example.com");

    private static Error BadId(string staffId) => new(BadIdCode,
        $"'{staffId}' is not a staff id: two capital letters and three " +
        "digits, like SF001");

    private static Error Missing(string staffId) => new(MissingCode,
        $"there is no employee {staffId}");

    private static Error UnknownDepartment(string department) =>
        new(DepartmentCode, $"there is no department '{department}'");
}
