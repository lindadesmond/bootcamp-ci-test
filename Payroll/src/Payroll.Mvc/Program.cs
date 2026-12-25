// Payroll.Mvc - Week 15 Track A lab (reference)
//   dotnet run     then open http://localhost:5209 and sign in
// The same AddPayroll as the console program and Payroll.Web; see
// PayrollMvc.cs for the pipeline. Week 11: sign in with a cookie; HR,
// Payroll and Employee each see their own pages. Add accounts first, with
// the console program: dotnet run -- users add amina.hr HR
using Payroll.Mvc;

WebApplication app = PayrollMvc.Build(args);
await app.RunAsync();
