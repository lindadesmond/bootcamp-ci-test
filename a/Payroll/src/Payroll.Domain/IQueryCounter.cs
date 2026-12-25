namespace Payroll.Domain;

// How many times this request has asked the database (Week 14). Scoped: each
// request counts for itself.
public interface IQueryCounter
{
    int Count { get; }
}
