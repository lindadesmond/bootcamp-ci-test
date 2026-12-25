using Payroll.Domain;

namespace Payroll.Mvc.Models;

// What DataTables sends when the server does the paging (Week 12):
//   ?draw=3&start=10&length=10&search[value]=obi
//    &order[0][name]=hireDate&order[0][dir]=desc
// Model binding fills this object (PayrollMvc.cs adds the provider that
// understands the square brackets).
public sealed class DataTableRequest
{
    public int Draw { get; set; }       // the question's number
    public int Start { get; set; }      // the first ROW wanted, from 0
    public int Length { get; set; } = EmployeeSearch.DefaultPageSize;
    public DataTableSearch Search { get; set; } = new();
    public List<DataTableOrder> Order { get; set; } = [];

    // Our pages count from 1. 0 (or less) is refused by EmployeeSearch.
    public int Page => Start < 0 || Length < 1 ? 0 : (Start / Length) + 1;

    // The names we know, and nothing else: whatever text the browser sends,
    // only these four columns can reach the database
    public EmployeeSort SortBy => Order.FirstOrDefault()?.Name switch
    {
        "staffId" => EmployeeSort.StaffId,
        "department" => EmployeeSort.Department,
        "hireDate" => EmployeeSort.HireDate,
        _ => EmployeeSort.Name,
    };

    public bool Descending => Order.FirstOrDefault()?.Dir == "desc";
}

public sealed class DataTableSearch
{
    public string? Value { get; set; }
}

public sealed class DataTableOrder
{
    public string? Name { get; set; }
    public string? Dir { get; set; }
}

// What DataTables expects back. As JSON: draw, recordsTotal, ...
public record DataTableResponse<T>(
    int Draw,                   // the same number: which question this answers
    int RecordsTotal,           // everybody
    int RecordsFiltered,        // those who match the search
    List<T> Data);              // this page of them

// One row of the employee table
public record EmployeeRow(string StaffId, string Name, string Department,
    string Kind, string Status, string HireDate)
{
    public static EmployeeRow From(EmployeeSummary e) =>
        new(e.StaffId, e.Name, e.Department, e.Kind, e.Status,
            e.HireDate.ToString("d MMM yyyy"));
}
