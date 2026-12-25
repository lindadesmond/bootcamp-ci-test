using Microsoft.Extensions.Caching.Memory;
using Payroll.Domain;

namespace Payroll.Hosting;

// Keeps shared figures in this server's memory (Week 14). Scoped, because
// the ports it asks are; the cache itself is ONE for the whole program, so
// what the first request fetched, the next ones find.
//
// Two ways to stay right:
//  - Forget...() when THIS program changes something: at once
//  - KeepFor, for changes it cannot see (the console program paid a month):
//    after five minutes at the latest
public sealed class PayrollFigures : IPayrollFigures
{
    public static readonly TimeSpan KeepFor = TimeSpan.FromMinutes(5);

    private const string MonthsKey = "figures:months";
    private const string DepartmentsKey = "figures:departments";
    private const string EmployeesKey = "figures:employees";

    private readonly IMemoryCache _cache;
    private readonly IPayRunStore _runs;
    private readonly IEmployeeDirectory _directory;

    public PayrollFigures(IMemoryCache cache, IPayRunStore runs,
        IEmployeeDirectory directory)
    {
        _cache = cache;
        _runs = runs;
        _directory = directory;
    }

    public Task<IReadOnlyList<MonthTotals>> MonthsAsync() =>
        KeepAsync<IReadOnlyList<MonthTotals>>(MonthsKey,
            async () => await _runs.MonthTotalsAsync());

    public async Task<IReadOnlyList<DepartmentCost>?> CostsAsync(
        PayPeriod period)
    {
        // Only months we know. Otherwise "not paid" would be remembered for
        // five minutes - and anybody could fill the memory with keys, by
        // asking for the months of the year 9999
        if (!(await MonthsAsync()).Any(m => m.Month == period.Key))
        {
            return null;
        }
        return await KeepAsync<IReadOnlyList<DepartmentCost>>(
            CostsKey(period.Key), async () => PayrollAnalytics
                .CostByDepartment((await _runs.LoadAsync(period))!));
    }

    public Task<IReadOnlyList<string>> DepartmentsAsync() =>
        KeepAsync<IReadOnlyList<string>>(DepartmentsKey,
            async () => await _directory.DepartmentsAsync());

    public Task<int> EmployeeCountAsync() =>
        KeepAsync(EmployeesKey, async () => (await _directory.SearchAsync(
            EmployeeSearch.Create(null, null, 1, 1).Value)).TotalCount);

    public void ForgetRuns()
    {
        if (_cache.TryGetValue(MonthsKey,
            out IReadOnlyList<MonthTotals>? months))
        {
            foreach (MonthTotals month in months!)
            {
                _cache.Remove(CostsKey(month.Month));
            }
        }
        _cache.Remove(MonthsKey);
    }

    public void ForgetStaff()
    {
        _cache.Remove(DepartmentsKey);
        _cache.Remove(EmployeesKey);
    }

    private static string CostsKey(string month) => $"figures:costs:{month}";

    // In the cache? That. If not: ask, keep the answer, return it. When
    // asking fails, the exception goes on and nothing is kept.
    private async Task<T> KeepAsync<T>(string key, Func<Task<T>> ask) =>
        (await _cache.GetOrCreateAsync(key, entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = KeepFor;
            return ask();
        }))!;
}
