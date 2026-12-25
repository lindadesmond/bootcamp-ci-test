using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Payroll.Domain;

namespace Payroll.Data;

// Everything Payroll.Data offers, registered in one call. The rest of the
// program asks for the ports (IPayRunStore, IEmployeeStore, ...) and never
// learns that EF Core and SQL Server are behind them.
public static class DataServiceCollectionExtensions
{
    public static IServiceCollection AddPayrollData(
        this IServiceCollection services,
        Func<IServiceProvider, string> connectionString)
    {
        // Scoped (one per web request, or per command): the DbContext and
        // everything that holds it
        // Week 14: "no connection" becomes one of our own exceptions
        UnavailableInterceptor unavailable = new();
        services.AddDbContext<PayrollDbContext>((provider, options) =>
            PayrollDbContext.Configure(options, connectionString(provider))
                .AddInterceptors(unavailable));
        services.AddScoped<PayrollImporter>();
        services.AddScoped<IPayRunStore, DbRunHistory>();
        services.AddScoped<IEmployeeStore, DbEmployeeStore>();
        services.AddScoped<IPayslipCrossCheck, StoredProcedurePayroll>();
        services.AddScoped<IStoreStatus, DbStoreStatus>();
        services.AddScoped<IStoreSetup, DbStoreSetup>();
        services.AddScoped<IEmployeeDirectory, DbEmployeeDirectory>();
        services.AddScoped<IEmployeeRegistry, DbEmployeeRegistry>();
        services.AddScoped<ITimesheets, DbTimesheets>();

        // Week 10 Track B: the people who may sign in, with Identity.
        // AddIdentityCore = users and passwords only: no cookies, no pages
        // (the API hands out JWTs instead).
        services.AddDbContext<AccountsDbContext>((provider, options) =>
            AccountsDbContext.Configure(options, connectionString(provider))
                .AddInterceptors(unavailable));
        services.AddIdentityCore<PayrollUser>(options =>
            {
                options.Password.RequiredLength = 12;
                options.Password.RequireNonAlphanumeric = false;
                // Five wrong passwords in a row lock the account 15 minutes
                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.DefaultLockoutTimeSpan =
                    TimeSpan.FromMinutes(15);
                options.User.RequireUniqueEmail = false;
            })
            .AddRoles<IdentityRole>()
            .AddEntityFrameworkStores<AccountsDbContext>();
        services.AddScoped<IAccountStore, IdentityAccountStore>();
        return services;
    }
}
