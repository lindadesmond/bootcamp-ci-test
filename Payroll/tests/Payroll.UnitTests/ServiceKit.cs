using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Payroll.Domain;
using Payroll.Hosting;

namespace Payroll.UnitTests;

// Given: the services with a mock behind every port. One place, so when a
// constructor changes, one file changes - not every test.
// (This file is different in Track A and Track B; the tests are the same.)
public sealed class ServiceKit
{
    public Mock<IEmployeeStore> Employees { get; } = new();
    public Mock<IPayRunStore> Runs { get; } = new();
    public Mock<IPayrollFigures> Figures { get; } = new();
    public Mock<IEmployeeDirectory> Directory { get; } = new();
    public Mock<IEmployeeRegistry> Registry { get; } = new();

    public PayrollService Payroll() => new(Employees.Object, Runs.Object,
        Mock.Of<IPayslipCrossCheck>(), Figures.Object,
        new PayrollCalculator(new NigeriaTaxRules2025()),
        Options.Create(new PayrollOptions()),
        NullLogger<PayrollService>.Instance);

    public EmployeeService Staff() => new(Directory.Object, Registry.Object,
        Figures.Object, NullLogger<EmployeeService>.Instance);

    // These people are in the database for that month
    public void People(PayPeriod month, params Employee[] people)
    {
        Mock<IEmployeeSource> source = new();
        source.Setup(s => s.LoadAsync())
            .ReturnsAsync(new EmployeeBatch([.. people], []));
        Employees.Setup(e => e.ForMonth(month)).Returns(source.Object);
    }
}
