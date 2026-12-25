// Checks for Payroll.Domain, Storage, Data, Hosting and Web - Week 15 lab
// (reference). Run: dotnet run
// Domain checks need no files; storage checks use a temporary folder;
// database checks build their own database, SahelPayrollChecks, from the
// migrations, and delete it at the end. The Week 7 checks start the web app
// on a free port against that database. The Week 8 checks read the compiled
// projects to see which layers use which.
using System.Globalization;

CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-NG");
return await Payroll.Checks.Checks.RunAllAsync();
