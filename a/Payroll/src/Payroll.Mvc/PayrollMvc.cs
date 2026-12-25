using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.Extensions.Options;
using Payroll.Hosting;
using Payroll.Mvc.Auth;
using Payroll.Mvc.Security;

namespace Payroll.Mvc;

// Builds the MVC app: the services, then the pipeline. A method (not just
// Program.cs) so the checks can start the same app on a free port.
public static class PayrollMvc
{
    public static WebApplication Build(string[] args,
        Action<WebApplicationBuilder>? adjust = null)
    {
        WebApplicationBuilder builder = WebApplication.CreateBuilder(
            new WebApplicationOptions
            {
                Args = args,
                // Controllers and compiled views are found in THIS assembly,
                // even when another program (the checks) starts the app
                ApplicationName = typeof(PayrollMvc).Assembly.GetName().Name,
            });

        // Week 10: every POST, PUT or DELETE must carry the anti-forgery
        // token that <form method="post"> writes (a hidden field plus a
        // cookie). A page on another site cannot read it, so it cannot
        // post a form to us in your name (cross-site request forgery).
        builder.Services.AddControllersWithViews(options =>
        {
            options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute());
            // Week 12: DataTables writes search[value]=obi in the address.
            // Model binding knows search.value; this provider translates.
            // Without it the search is silently ignored.
            options.ValueProviderFactories.Add(
                new JQueryQueryStringValueProviderFactory());
        });
        builder.Services.AddPayroll(builder.Configuration);
        // Week 11: who you are (a cookie), then what you may open (policies)
        builder.Services.AddPayrollCookie(builder.Environment);
        builder.Services.AddPayrollPolicies();

        // Week 14: how strict the content policy is
        builder.Services.AddOptions<SecurityOptions>()
            .Bind(builder.Configuration.GetSection(SecurityOptions.Section))
            .ValidateOnStart();
        builder.Services.AddSingleton<IValidateOptions<SecurityOptions>,
            SecurityOptionsValidator>();

        // Week 17: the server asks after every deployment: are you well?
        builder.Services.AddHealthChecks()
            .AddCheck<DatabaseHealthCheck>("database");

        adjust?.Invoke(builder);
        WebApplication app = builder.Build();

        // Week 14: the clock, around everything else
        app.UseMiddleware<RequestTimingMiddleware>();
        // The request flow, in order (session 1):
        // 1. An exception becomes the friendly Error page - except while
        //    developing, when you want to see the exception itself
        if (!app.Environment.IsDevelopment())
        {
            app.UseExceptionHandler("/Home/Error");
        }
        // 2. An empty 404 (no route, or NotFound() from an action) is run
        //    again as /Home/Status/404, so the person sees a real page
        app.UseStatusCodePagesWithReExecute("/Home/Status/{0}");
        // Week 14: AFTER the two above. Both run the rest again to make an
        // error page, so the error page gets its headers too.
        app.UseMiddleware<SecurityHeadersMiddleware>();
        // 3. Routing picks the endpoint
        app.UseRouting();
        // 4. Week 11: who is this (reads the cookie), then: may they open
        //    the endpoint that routing picked? In this order.
        app.UseAuthentication();
        app.UseAuthorization();
        // 5. The endpoints. The sign-in page needs its styles and scripts
        //    before anyone has signed in, so these are open to all.
        app.MapStaticAssets().AllowAnonymous();
        // Week 17: open to all, and it says one word: Healthy or Unhealthy
        app.MapHealthChecks("/health").AllowAnonymous();
        // Conventional route: /{controller}/{action}/{id?} - Home uses it.
        // Employees and Runs use attribute routes ([Route] on the class).
        app.MapControllerRoute(
            name: "default",
            pattern: "{controller=Home}/{action=Index}/{id?}")
            .WithStaticAssets();
        return app;
    }
}
