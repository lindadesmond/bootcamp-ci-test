namespace Payroll.Domain;

// A port (Week 15): makes an empty store ready, or brings an older one up to
// date. A container has no SDK and no "dotnet ef", so the program itself can
// do it: dotnet run -- db migrate. The tests use it too.
public interface IStoreSetup
{
    Task UpdateAsync();
}
