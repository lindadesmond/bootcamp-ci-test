using Microsoft.Extensions.Diagnostics.HealthChecks;
using Payroll.Domain;

namespace Payroll.Web;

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

    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        return await _store.CanConnectAsync(cancellationToken)
            ? HealthCheckResult.Healthy("SQL Server answers")
            : HealthCheckResult.Unhealthy("SQL Server does not answer");
    }
}
