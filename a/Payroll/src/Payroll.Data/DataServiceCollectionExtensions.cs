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
        services.AddDbContext<PayrollDbContext>((provider, options) =>
            PayrollDbContext.Configure(options, connectionString(provider))
                .AddInterceptors(provider.GetRequiredService<QueryCounter>()));
        // Week 14: one counter for each request. Asked for as IQueryCounter,
        // it must be the SAME object that watches the DbContext.
        services.AddScoped<QueryCounter>();
        services.AddScoped<IQueryCounter>(provider =>
            provider.GetRequiredService<QueryCounter>());
        services.AddScoped<PayrollImporter>();
        services.AddScoped<IPayRunStore, DbRunHistory>();
        services.AddScoped<IEmployeeStore, DbEmployeeStore>();
        services.AddScoped<IPayslipCrossCheck, StoredProcedurePayroll>();
        services.AddScoped<IStoreStatus, DbStoreStatus>();
        services.AddScoped<IStoreSetup, DbStoreSetup>();
        services.AddScoped<IEmployeeDirectory, DbEmployeeDirectory>();
        services.AddScoped<IEmployeeRegistry, DbEmployeeRegistry>();
        services.AddScoped<IDocumentRegister, DbDocumentRegister>();
        services.AddScoped<IPayslipMailLog, DbPayslipMailLog>();
        services.AddScoped<IAnnualTax, DbAnnualTax>();

        // Week 11 Track A: the people who may sign in, with Identity.
        // AddIdentityCore = users, passwords and lockout only. The cookie
        // and the pages belong to the web layer: Payroll.Mvc.
        services.AddDbContext<AccountsDbContext>((provider, options) =>
            AccountsDbContext.Configure(options, connectionString(provider)));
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
