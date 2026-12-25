namespace Payroll.Domain;

// A whole data source cannot be used: the file is missing, is not valid JSON,
// or has the wrong header. Nothing sensible can happen next, so this is an
// exception, not a Result. The program reports it and stops.
public sealed class PayrollDataException : Exception
{
    public PayrollDataException(string dataSource, string message,
        Exception? innerException = null)
        : base($"{dataSource}: {message}", innerException)
    {
        DataSource = dataSource;
    }

    public string DataSource { get; }   // the file or folder at fault
}
