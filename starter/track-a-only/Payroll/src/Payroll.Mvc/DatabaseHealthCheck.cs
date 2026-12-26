using Microsoft.Extensions.Diagnostics.HealthChecks;
using Payroll.Domain;

namespace Payroll.Mvc;

// GET /health: 200 "Healthy" when SQL Server answers, 503 "Unhealthy" when
// it does not - what a load balancer or a monitoring tool asks. It asks the
// IStoreStatus port (Week 8), so the web app never touches the DbContext.
public sealed class DatabaseHealthCheck : IHealthCheck
{
    private readonly IStoreStatus _store;

    public DatabaseHealthCheck(IStoreStatus store)
    {
        _store = store;
    }

    public Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        // TODO 6: ask _store.CanConnectAsync(cancellationToken). Yes? Then
        // HealthCheckResult.Healthy("..."). No? Then Unhealthy("...").
        // Then two lines in PayrollMvc.cs: AddHealthChecks().AddCheck and
        // MapHealthChecks("/health").AllowAnonymous()
        throw new NotImplementedException("TODO 6");
    }
}
