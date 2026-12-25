namespace Payroll.Domain;

// A port: can the store be reached right now? The web app's /health asks it.
public interface IStoreStatus
{
    Task<bool> CanConnectAsync(CancellationToken cancellationToken);
}
