using Microsoft.AspNetCore.Authorization;
using Payroll.Hosting;

namespace Payroll.Web.Auth;

// Who may call what (Week 10 Track B). Each endpoint names ONE policy; the
// policy says which roles (or claims) pass. Anything that names no policy
// still needs a signed-in caller: the FALLBACK policy. Closed by default -
// forgetting a line refuses a request instead of opening the data.
public static class Policies
{
    public const string ReadStaff = "ReadStaff";      // HR, Payroll
    public const string ChangeStaff = "ChangeStaff";  // HR
    public const string ReadPay = "ReadPay";          // Payroll
    public const string ChangePay = "ChangePay";      // Payroll (Week 13)
    public const string OwnPay = "OwnPay";            // an Employee, own only

    public static void AddPayrollPolicies(this IServiceCollection services) =>
        services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder()
                .RequireAuthenticatedUser().Build())
            .AddPolicy(ReadStaff, policy =>
                policy.RequireRole(PayrollRoles.HR, PayrollRoles.Payroll))
            .AddPolicy(ChangeStaff, policy =>
                policy.RequireRole(PayrollRoles.HR))
            .AddPolicy(ReadPay, policy =>
                policy.RequireRole(PayrollRoles.Payroll))
            .AddPolicy(ChangePay, policy =>
                policy.RequireRole(PayrollRoles.Payroll))
            .AddPolicy(OwnPay, policy => policy
                .RequireRole(PayrollRoles.Employee)
                .RequireClaim(PayrollRoles.StaffIdClaim));
}
