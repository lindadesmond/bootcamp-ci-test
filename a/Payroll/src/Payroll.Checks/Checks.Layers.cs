using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using Payroll.Data;
using Payroll.Domain;
using Payroll.Hosting;
using Payroll.Storage;
using Payroll.Web;

namespace Payroll.Checks;

// Week 8: the layer boundaries, read from the COMPILED assemblies - what the
// code really uses, not what a .csproj allows. A project reference that no
// code uses does not appear; a type used from another project always does.
// The new types (the ports, AddPayrollData) are found by name, so these
// checks build before you have written them.
public static partial class Checks
{
    private static readonly string[] Ports =
    [
        "IEmployeeStore", "IPayRunStore", "IPayslipCrossCheck", "IStoreStatus",
        "IEmployeeDirectory", "IEmployeeRegistry", "IAccountStore",
        "IDocumentRegister", "IPayslipMailLog",
    ];

    private static readonly Assembly DomainCode = typeof(PayPeriod).Assembly;
    private static readonly Assembly StorageCode =
        typeof(CsvEmployeeSource).Assembly;
    private static readonly Assembly DataCode =
        typeof(PayrollDbContext).Assembly;
    private static readonly Assembly HostingCode =
        typeof(PayrollService).Assembly;
    private static readonly Assembly WebCode = typeof(PayrollWeb).Assembly;

    private static void Week8()
    {
        Section("Week 8 Monday: the layer boundaries");
        Expect("Domain uses nothing but .NET itself", "(none)",
            () => Problems(Uses(DomainCode).Where(n => !IsDotNet(n))));
        Expect("Storage and Data never use Hosting or Web", "(none)",
            () => Problems(Uses(StorageCode).Concat(Uses(DataCode))
                .Where(n => n is "Payroll.Hosting" or "Payroll.Web")));
        Expect("The Domain has its ports", string.Join(' ', Ports),
            () => string.Join(' ', Ports.Where(p => Port(p) is not null)));
        foreach (string port in Ports)
        {
            Expect($"{port} has an adapter in Payroll.Data", true,
                () => Port(port) is { } type && DataCode.GetTypes()
                    .Any(t => t.IsClass && type.IsAssignableFrom(t)));
        }
        Expect("AddPayrollData registers the DbContext and each port, scoped",
            "(none)", AddPayrollDataProblems);
        Expect("Hosting never uses EF Core", "(none)",
            () => Problems(Uses(HostingCode).Where(IsEfCore)));
        Expect("The container answers every port from Payroll.Data", "(none)",
            () =>
            {
                ServiceCollection services = new();
                services.AddLogging();
                services.AddPayroll(Settings("Server=nowhere"));
                return Problems(Ports.Where(p => !services.Any(d =>
                    d.ServiceType.Name == p &&
                    d.ImplementationType?.Assembly == DataCode)));
            });
        Expect("PayrollService asks only for ports and Domain types", "(none)",
            () => Problems(typeof(PayrollService).GetConstructors()
                .SelectMany(c => c.GetParameters())
                .Select(p => p.ParameterType)
                .Where(t => t.Assembly != DomainCode && !t.Assembly
                    .GetName().Name!.StartsWith("Microsoft.Extensions"))
                .Select(t => t.Name)));
        Expect("Web never uses Payroll.Data, Payroll.Storage or EF Core",
            "(none)",
            () => Problems(Uses(WebCode).Where(n => IsEfCore(n) ||
                n is "Payroll.Data" or "Payroll.Storage")));
        Expect("Outside Payroll.Data, nobody can make a class that holds the " +
            "DbContext", "(none)",
            () => Problems(DataCode.GetExportedTypes()
                .Where(t => t.GetConstructors().Any(c => c.GetParameters()
                    .Any(p => p.ParameterType == typeof(PayrollDbContext))))
                .Select(t => t.Name)));

        Section("Week 8: your own rule");
        MyRule();
    }

    // Earlier weeks: a rule of your own below this line (MyRule)
    private static void MyRule()
    {
        Expect("MyRule: Storage never uses EF Core or SQL Server", "(none)",
            () => Problems(Uses(StorageCode).Where(n => IsEfCore(n) ||
                n.StartsWith("Microsoft.Data.SqlClient"))));
    }

    // ---- helpers ----

    // The assemblies a compiled project really uses, by name
    private static IEnumerable<string> Uses(Assembly assembly) =>
        assembly.GetReferencedAssemblies().Select(a => a.Name!).Order();

    private static bool IsDotNet(string name) =>
        name == "netstandard" || name.StartsWith("System");

    private static bool IsEfCore(string name) =>
        name.StartsWith("Microsoft.EntityFrameworkCore");

    private static Type? Port(string name) =>
        DomainCode.GetType($"Payroll.Domain.{name}") is { IsInterface: true } t
            ? t : null;

    // "(none)" when the list is empty, else the offenders
    private static string Problems(IEnumerable<string> found)
    {
        List<string> list = found.Distinct().ToList();
        return list.Count == 0 ? "(none)" : string.Join(", ", list);
    }

    private static string AddPayrollDataProblems()
    {
        MethodInfo? add = DataCode
            .GetType("Payroll.Data.DataServiceCollectionExtensions")
            ?.GetMethod("AddPayrollData");
        if (add is null)
        {
            return "no AddPayrollData in Payroll.Data";
        }
        ServiceCollection services = new();
        Func<IServiceProvider, string> connection = _ => "Server=nowhere";
        add.Invoke(null, [services, connection]);
        return Problems(Ports.Append(nameof(PayrollDbContext))
            .Append(nameof(AccountsDbContext))
            .Where(p => !services.Any(d => d.ServiceType.Name == p &&
                d.Lifetime == ServiceLifetime.Scoped)));
    }
}
