using Payroll.Hosting;

namespace Payroll.Mvc.Models;

// One pay run's page: the figures, and how many of its payslips have not
// been e-mailed yet (Week 13)
public sealed record RunPageViewModel(RunDetails Run, int PayslipsWaiting);
