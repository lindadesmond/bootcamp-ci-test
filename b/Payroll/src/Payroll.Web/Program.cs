// Payroll.Web - Week 15 Track B lab (reference)
//   dotnet user-secrets set "Jwt:SigningKey" "<32+ random characters>"
//   dotnet run          then open http://localhost:5207/swagger
// The same AddPayroll as the console program; see PayrollWeb.cs for the
// pipeline, Auth/ for sign-in (JWT + refresh tokens) and the role policies,
// and EmployeeEndpoints.cs for the employees resource.
using Payroll.Web;

WebApplication app = PayrollWeb.Build(args);
await app.RunAsync();
