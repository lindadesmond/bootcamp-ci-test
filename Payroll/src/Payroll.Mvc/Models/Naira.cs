using System.Globalization;

namespace Payroll.Mvc.Models;

// Money as the pages show it: ₦1,234,567.89 whatever the server's culture
public static class Naira
{
    public static string Format(decimal amount) =>
        "\u20A6" + amount.ToString("N2", CultureInfo.InvariantCulture);
}
