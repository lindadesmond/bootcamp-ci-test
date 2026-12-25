// Payroll.Web - Week 8 lab (reference)
//   dotnet run          then open http://localhost:5207/api/runs
// The same AddPayroll as the console program; see PayrollWeb.cs for the
// pipeline. Read-only for now: Week 9 adds pages (Track A) or a full REST API
// (Track B), and Weeks 10-11 add sign-in.
using Payroll.Web;

WebApplication app = PayrollWeb.Build(args);
await app.RunAsync();
