namespace Payroll.Domain;

// Where finished payroll runs are kept, so later months can be compared.
public interface IRunHistory
{
    Task SaveAsync(RunSummary run);

    // Every saved run, oldest first.
    Task<List<RunSummary>> LoadAllAsync();
}
