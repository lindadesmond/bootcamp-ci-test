namespace Payroll.Domain;

// The place where the payroll is kept cannot be reached (Week 14). Nothing
// is wrong with the question: the same one may work in a minute. The API
// answers 503, not 500.
public sealed class PayrollUnavailableException : Exception
{
    public PayrollUnavailableException(Exception innerException)
        : base("The payroll database cannot be reached", innerException)
    {
    }
}
