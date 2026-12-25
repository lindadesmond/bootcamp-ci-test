using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Payroll.Checks;

// Counts the SQL commands EF Core sends, so a check can say "this was ONE
// query" (and catch the N+1 problem).
public sealed class CommandCounter : DbCommandInterceptor
{
    public int Count { get; set; }

    public override ValueTask<InterceptionResult<DbDataReader>>
        ReaderExecutingAsync(DbCommand command, CommandEventData eventData,
            InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
    {
        Count++;
        return base.ReaderExecutingAsync(command, eventData, result,
            cancellationToken);
    }
}
