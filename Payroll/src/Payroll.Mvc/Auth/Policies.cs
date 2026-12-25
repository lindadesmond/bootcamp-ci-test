using Microsoft.AspNetCore.Authorization;
using Payroll.Hosting;

namespace Payroll.Mvc.Auth;

// Who may open what (Week 11): the same four policies as Track B's API.
// A controller or action names a policy; the policy says which roles (or
// claims) pass. A page that names none still needs a signed-in person: the
// FALLBACK policy. Closed by default - forgetting an attribute sends people
// to the sign-in page instead of showing everyone's pay.
public static class Policies
{
    public const string ReadStaff = "ReadStaff";      // HR, Payroll
    public const string ChangeStaff = "ChangeStaff";  // HR
    public const string ReadPay = "ReadPay";          // Payroll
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
            .AddPolicy(OwnPay, policy => policy
                .RequireRole(PayrollRoles.Employee)
                .RequireClaim(PayrollRoles.StaffIdClaim));
}
