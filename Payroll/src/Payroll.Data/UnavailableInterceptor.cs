using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Payroll.Domain;

namespace Payroll.Data;

// EF Core calls this when it could not even open a connection (Week 14).
// Only Payroll.Data knows what a SqlException is, so the translation into
// one of OUR exceptions is made here.
internal sealed class UnavailableInterceptor : DbConnectionInterceptor
{
    public override Task ConnectionFailedAsync(DbConnection connection,
        ConnectionErrorEventData eventData,
        CancellationToken cancellationToken = default) =>
        eventData.Exception is OperationCanceledException
            ? Task.CompletedTask        // the caller went away: not our news
            : throw new PayrollUnavailableException(eventData.Exception);
}
