using Payroll.Domain;
using Payroll.Hosting;
using static Payroll.UnitTests.TestData;

namespace Payroll.UnitTests;

// TODO 5. The worst thing this program could do is pay a month twice.
// ServiceKit (given) builds the service from the mocks.
public class PayrollServiceTests
{
    private readonly ServiceKit _kit = new();

    [Fact]
    public async Task A_month_is_paid_and_saved()
    {
        _kit.People(April, Salaried(), Casual());

        Result<PayrollResult> paid = await _kit.Payroll()
            .PayAsync(April, new SilentReport());

        Assert.True(paid.IsSuccess);
        _kit.Runs.Verify(r => r.SaveAsync(It.Is<RunSummary>(run =>
            run.Period.Key == "2027-04" && run.Payslips.Count == 2)),
            Times.Once);
    }

    [Fact]
    public async Task A_paid_month_is_refused_and_nothing_is_saved()
    {
        _kit.People(April, Salaried());
        _kit.Runs.Setup(r => r.IsPaidAsync(April)).ReturnsAsync(true);

        Result<PayrollResult> paid = await _kit.Payroll()
            .PayAsync(April, new SilentReport());

        Assert.Equal("run.paid", paid.Error!.Code);
        _kit.Runs.Verify(r => r.SaveAsync(It.IsAny<RunSummary>()),
            Times.Never);
    }

    [Fact]
    public async Task When_the_people_cannot_be_read_nothing_is_saved()
    {
        Mock<IEmployeeSource> broken = new();
        broken.Setup(s => s.LoadAsync())
            .ThrowsAsync(new PayrollDataException("employees", "gone"));
        _kit.Employees.Setup(e => e.ForMonth(April)).Returns(broken.Object);

        await Assert.ThrowsAsync<PayrollDataException>(
            () => _kit.Payroll().PayAsync(April, new SilentReport()));

        _kit.Runs.Verify(r => r.SaveAsync(It.IsAny<RunSummary>()),
            Times.Never);
    }
}
