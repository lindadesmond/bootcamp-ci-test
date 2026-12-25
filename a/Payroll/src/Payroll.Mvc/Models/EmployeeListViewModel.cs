using Microsoft.AspNetCore.Mvc.Rendering;
using Payroll.Domain;

namespace Payroll.Mvc.Models;

// The employee list: one page of people, and the filters that chose them
public sealed class EmployeeListViewModel
{
    public bool CanChange { get; init; }        // Week 11: "Add an employee"
    public required Page<EmployeeSummary> Page { get; init; }
    public string? Department { get; init; }   // the filter, or null
    public string? Search { get; init; }       // the search text, or null
    public required List<SelectListItem> Departments { get; init; }

    public bool IsFiltered => Department is not null || Search is not null;

    // The query string for another page with the SAME filters, for
    // asp-all-route-data: page 2 of Warehouse stays Warehouse
    public Dictionary<string, string> RouteFor(int page)
    {
        Dictionary<string, string> values = new() { ["page"] = $"{page}" };
        if (Department is not null)
        {
            values["department"] = Department;
        }
        if (Search is not null)
        {
            values["q"] = Search;
        }
        return values;
    }
}
