using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Payroll.Data;
using Payroll.Domain;
using Payroll.Mail;
using Payroll.Reports;
using Payroll.Storage;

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

        services.AddOptions<DocumentOptions>()
            .Bind(configuration.GetSection(DocumentOptions.Section))
            .ValidateOnStart();
        services.AddSingleton<IValidateOptions<DocumentOptions>,
            DocumentOptionsValidator>();
        services.AddOptions<MailOptions>()
            .Bind(configuration.GetSection(MailOptions.Section))
            .ValidateOnStart();
        services.AddSingleton<IValidateOptions<MailOptions>,
            MailOptionsValidator>();

        // The ports' adapters, from Payroll.Data: the one line in Hosting
        // that names that project. The connection string comes from options.
        services.AddPayrollData(provider => provider
            .GetRequiredService<IOptions<DatabaseOptions>>().Value.Payroll);

        // Week 14: one cache for the whole program (a singleton), and the
        // figures that are kept in it
        services.AddMemoryCache();
        services.AddScoped<IPayrollFigures, PayrollFigures>();

        // Scoped: the application service holds the request's adapters
        services.AddScoped<PayrollService>();
        services.AddScoped<EmployeeService>();
        services.AddScoped<AccountService>();
        services.AddScoped<DocumentService>();
        services.AddScoped<ReportService>();
        services.AddScoped<PayslipMailService>();
        // The clock, as a service: the checks can move time forward
        services.TryAddSingleton(TimeProvider.System);

        // Singleton (one for the whole program): no state, safe to share
        services.AddSingleton<ITaxRules, NigeriaTaxRules2025>();
        services.AddSingleton<PayrollCalculator>();
        AddFilesAndMail(services);
        return services;
    }

    // Week 13: four more ports, answered by Payroll.Storage, .Reports and
    // .Mail. They hold no request's data, so one of each is enough.
    private static void AddFilesAndMail(IServiceCollection services)
    {
        services.AddSingleton<IFileStore>(provider => new FolderFileStore(
            provider.GetRequiredService<IOptions<DocumentOptions>>()
                .Value.Folder));
        services.AddSingleton<IPayslipDocument, PayslipPdf>();
        services.AddSingleton<IRunWorkbook, RunWorkbook>();
        // Which sender: a SETTING decides, no code changes
        services.AddSingleton<IMailSender>(provider =>
        {
            MailOptions mail = provider
                .GetRequiredService<IOptions<MailOptions>>().Value;
            return mail.Mode == MailMode.Smtp
                ? new SmtpMailSender(mail)
                : new FolderMailSender(mail);
        });
    }
}
