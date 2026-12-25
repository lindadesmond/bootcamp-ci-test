using Payroll.Domain;
using Payroll.Hosting;
using static Payroll.UnitTests.TestData;

namespace Payroll.UnitTests;

// TODO 6. The rules for somebody new. March is paid; the mocks say so.
public class EmployeeServiceTests
{
    private readonly ServiceKit _kit = new();

    public EmployeeServiceTests()
    {
        // The constructor runs before EACH test: every test gets a new
        // object, new mocks, and nothing from the test before
        _kit.Registry.Setup(r => r.DepartmentExistsAsync("Sales"))
            .ReturnsAsync(true);
        _kit.Registry.Setup(r => r.LastPaidDayAsync())
            .ReturnsAsync(On(2027, 3, 31));
    }

    [Fact]
    public async Task Somebody_who_starts_after_the_paid_month_is_added()
    {
        NewEmployee kemi = Joining(On(2027, 4, 1));
        // After saving, the service reads the person back
        _kit.Directory.Setup(d => d.FindAsync("SF050")).ReturnsAsync(
            new EmployeeProfile("SF050", kemi.Name, "Sales", "Salaried",
                "Active", kemi.HireDate, null, 0m, kemi.Salary, null));

        Result<EmployeeProfile> added = await _kit.Staff().AddAsync(kemi);

        Assert.Equal("Kemi Balogun", added.Value.Name);
        _kit.Registry.Verify(r => r.AddAsync(kemi), Times.Once);
    }

    [Fact]
    public async Task Nobody_joins_a_month_that_is_already_paid()
    {
        await RefusedAsync(EmployeeService.PaidMonthCode,
            Joining(On(2027, 3, 31)));
    }

    [Fact]
    public async Task A_staff_id_is_used_once()
    {
        _kit.Registry.Setup(r => r.ExistsAsync("SF050")).ReturnsAsync(true);

        await RefusedAsync(EmployeeService.ExistsCode,
            Joining(On(2027, 4, 1)));
    }

    [Theory]
    [InlineData("sf050")]
    [InlineData("SF50")]
    [InlineData("SF0500")]
    [InlineData("")]
    public async Task A_staff_id_has_two_letters_and_three_digits(string id)
    {
        await RefusedAsync(EmployeeService.BadIdCode,
            Joining(On(2027, 4, 1), id));
    }

    [Fact]
    public async Task The_department_must_exist()
    {
        await RefusedAsync(EmployeeService.DepartmentCode,
            Joining(On(2027, 4, 1)) with { Department = "Space travel" });
    }

    // The same two questions for every refusal: the right reason, and
    // really nothing saved
    private async Task RefusedAsync(string code, NewEmployee person)
    {
        Result<EmployeeProfile> added = await _kit.Staff().AddAsync(person);

        Assert.Equal(code, added.Error?.Code);
        _kit.Registry.Verify(r => r.AddAsync(It.IsAny<NewEmployee>()),
            Times.Never);
    }
}
