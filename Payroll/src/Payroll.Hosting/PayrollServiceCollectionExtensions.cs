using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Payroll.Data;
using Payroll.Domain;

namespace Payroll.Hosting;

// The composition root, in one place: the web app and the console program
// both call services.AddPayroll(configuration). Weeks 3-6 wired these
// objects by hand in Program.cs; now the container builds them.
public static class PayrollServiceCollectionExtensions
{
    public static IServiceCollection AddPayroll(
        this IServiceCollection services, IConfiguration configuration)
    {
        // Options: bound from configuration, checked when the host starts
        services.AddOptions<PayrollOptions>()
            .Bind(configuration.GetSection(PayrollOptions.Section))
            .ValidateOnStart();
        services.AddSingleton<IValidateOptions<PayrollOptions>,
            PayrollOptionsValidator>();
        services.AddOptions<DatabaseOptions>()
            .Bind(configuration.GetSection(DatabaseOptions.Section))
            .ValidateOnStart();
        services.AddSingleton<IValidateOptions<DatabaseOptions>,
            DatabaseOptionsValidator>();

        // The ports' adapters, from Payroll.Data: the one line in Hosting
        // that names that project. The connection string comes from options.
        services.AddPayrollData(provider => provider
            .GetRequiredService<IOptions<DatabaseOptions>>().Value.Payroll);

        // Scoped: the application service holds the request's adapters
        services.AddScoped<PayrollService>();
        services.AddScoped<PayRunService>();
        services.AddScoped<EmployeeService>();
        services.AddScoped<AccountService>();
        // The clock, as a service: the checks can move time forward
        services.TryAddSingleton(TimeProvider.System);

        // Singleton (one for the whole program): no state, safe to share
        services.AddSingleton<ITaxRules, NigeriaTaxRules2025>();
        services.AddSingleton<PayrollCalculator>();
        return services;
    }
}
