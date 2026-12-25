using Payroll.Domain;
using static Payroll.UnitTests.TestData;

namespace Payroll.UnitTests;

// TODO 4. The first mocks. PayrollRun asks an IEmployeeSource for people and
// hands the result to an IPayrollReport: here both are Moq's.
public class PayrollRunTests
{
    private readonly Mock<IEmployeeSource> _source = new();
    private readonly Mock<IPayrollReport> _report = new();

    private Task<PayrollResult> RunAsync(params Employee[] people)
    {
        _source.Setup(s => s.LoadAsync())
            .ReturnsAsync(new EmployeeBatch([.. people], []));
        PayrollCalculator calculator = new(new NigeriaTaxRules2025());
        return new PayrollRun(_source.Object, calculator, _report.Object)
            .RunAsync(April);
    }

    [Fact]
    public async Task Pays_Amaka_what_we_worked_out_by_hand()
    {
        PayrollResult result = await RunAsync(Salaried());

        Payslip amaka = Assert.Single(result.Payslips);
        Assert.Equal(45_815m, amaka.Paye);
        Assert.Equal(335_935m, amaka.Net);
    }

    [Fact]
    public async Task Adds_everybody_up()
    {
        PayrollResult result = await RunAsync(Salaried(),
            Casual(days: 10, rate: 6_000m));

        Assert.Equal(2, result.Totals.People);
        Assert.Equal(480_000m, result.Totals.Gross);
        Assert.Equal(395_935m, result.Totals.Net);
    }

    [Fact]
    public async Task Somebody_suspended_gets_no_payslip_but_a_reason()
    {
        Employee suspended = Salaried();
        suspended.Suspend();

        PayrollResult result = await RunAsync(suspended, Casual());

        Assert.Equal("CW001", Assert.Single(result.Payslips).Employee.StaffId);
        Assert.Equal("SF001 Amaka Obi: suspended without pay",
            Assert.Single(result.NotPaid));
    }

    [Fact]
    public async Task Writes_the_report_once_with_the_result()
    {
        PayrollResult result = await RunAsync(Salaried());

        _report.Verify(r => r.Write(result), Times.Once);
    }
}
