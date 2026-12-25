using Payroll.Domain;

namespace Payroll.UnitTests;

// Given: what a test looks like. The name says what must be true, so a red
// line in the list explains itself.
public class MoneyTests
{
    [Fact]
    public void Half_a_kobo_goes_up()
    {
        // Arrange
        decimal amount = 10.005m;

        // Act
        decimal kobo = Money.Kobo(amount);

        // Assert: what we expect comes first
        Assert.Equal(10.01m, kobo);
    }

    // One test, several rows. An attribute cannot hold a decimal, and a
    // double is not exact (10.01 becomes 10.00999...), so: whole numbers.
    [Theory]
    [InlineData(10_004, 10_00)]
    [InlineData(10_005, 10_01)]
    [InlineData(-10_005, -10_01)]
    public void Rounds_to_the_nearest_kobo(int thousandths, int kobo)
    {
        Assert.Equal(kobo / 100m, Money.Kobo(thousandths / 1000m));
    }
}
