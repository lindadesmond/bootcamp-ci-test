namespace Payroll.Domain;

// Where the employees for a run come from. Rows that cannot be used come back
// in EmployeeBatch.Rejected; a source that cannot be read at all throws
// PayrollDataException. Reading files or a database waits for the disk or
// the network, so it is asynchronous: callers await it.
public interface IEmployeeSource
{
    Task<EmployeeBatch> LoadAsync();
}
