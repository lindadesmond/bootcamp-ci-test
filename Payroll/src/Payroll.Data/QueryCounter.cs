using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Payroll.Domain;

namespace Payroll.Data;

// EF Core calls an interceptor before every command it sends (Week 14).
// This one only counts. It changes nothing: "result" goes back as it came.
internal sealed class QueryCounter : DbCommandInterceptor, IQueryCounter
{
    public int Count { get; private set; }

    public override ValueTask<InterceptionResult<DbDataReader>>
        ReaderExecutingAsync(DbCommand command, CommandEventData eventData,
            InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
    {
        Count++;
        return ValueTask.FromResult(result);
    }

    public override ValueTask<InterceptionResult<int>>
        NonQueryExecutingAsync(DbCommand command, CommandEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
    {
        Count++;
        return ValueTask.FromResult(result);
    }
}
