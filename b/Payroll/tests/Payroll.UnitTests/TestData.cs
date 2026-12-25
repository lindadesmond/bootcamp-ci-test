using Payroll.Domain;

namespace Payroll.UnitTests;

// Given: people for the tests. A test names only what it is ABOUT; the rest
// is ordinary. "Hired in 2020" matters in one test, and in the others it
// would only be noise.
public static class TestData
{
    public static readonly PayPeriod April = new(2027, 4);   // 30 days

    // Amaka: 420,000 a month. Week 1 worked her pay out by hand: 335,935
    public static SalariedEmployee Salaried(string id = "SF001",
        DateOnly? hired = null, decimal basic = 250_000m,
        decimal housing = 100_000m, decimal transport = 50_000m,
        decimal other = 20_000m, decimal rent = 1_800_000m) =>
        new(id, "Amaka Obi", "Finance", hired ?? new DateOnly(2024, 1, 1),
            rent, basic, housing, transport, other, joinsNhf: true);

    public static DailyPaidEmployee Casual(string id = "CW001",
        int days = 20, decimal rate = 6_500m, DateOnly? hired = null) =>
        new(id, "Sunday Okon", "Warehouse",
            hired ?? new DateOnly(2025, 1, 1), 0m, rate, days);

    public static DateOnly On(int year, int month, int day) =>
        new(year, month, day);

    // What AddAsync is given when somebody joins
    public static NewEmployee Joining(DateOnly hired, string id = "SF050") =>
        new(id, "Kemi Balogun", "Sales", "Salaried", hired, 0m,
            new SalaryDetails(hired, 200_000m, 80_000m, 40_000m, 0m, false),
            null);
}
