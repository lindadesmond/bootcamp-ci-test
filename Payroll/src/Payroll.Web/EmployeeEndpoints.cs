using Microsoft.AspNetCore.Http.HttpResults;
using Payroll.Domain;
using Payroll.Hosting;
using Payroll.Web.Auth;
using Payroll.Web.Contracts;

namespace Payroll.Web;

// The employees resource (Week 9 Track B). REST: the URL names the THING,
// the HTTP method says what to do with it.
//   GET    /api/employees                    list (filter, search, pages)
//   GET    /api/employees/{staffId}          one person
//   POST   /api/employees                    someone joins      -> 201
//   PUT    /api/employees/{staffId}          correct details    -> 204
//   DELETE /api/employees/{staffId}?lastDay= someone leaves     -> 204
//   GET    /api/employees/{staffId}/payslips[/{month}]  read-only
// Each endpoint is thin: DTO in, EmployeeService, DTO out. The Results<...>
// return types list every answer, and the OpenAPI document is made from them.
// Week 10: each endpoint names who may call it (Auth/Policies.cs):
// reading people = HR or Payroll; changing them = HR; payslips = Payroll.
public static class EmployeeEndpoints
{
    public static void MapEmployees(this IEndpointRouteBuilder app)
    {
        RouteGroupBuilder employees = app.MapGroup(EmployeeMappings.Root)
            .WithTags("Employees")
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        // ProblemHttpResult does not say WHICH error codes it can give, so
        // each endpoint lists them for the OpenAPI document
        employees.MapGet("/", ListAsync)
            .RequireAuthorization(Policies.ReadStaff)
            .WithSummary("List employees, a page at a time")
            .ProducesValidationProblem();
        employees.MapGet("/{staffId}", GetAsync)
            .RequireAuthorization(Policies.ReadStaff)
            .WithName("GetEmployee")
            .WithSummary("One employee, with their pay now")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound);
        employees.MapPost("/", CreateAsync)
            .RequireAuthorization(Policies.ChangeStaff)
            .WithSummary("Add an employee who is joining")
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status409Conflict);
        employees.MapPut("/{staffId}", UpdateAsync)
            .RequireAuthorization(Policies.ChangeStaff)
            .WithSummary("Correct an employee's name, department or rent")
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);
        employees.MapDelete("/{staffId}", ExitAsync)
            .RequireAuthorization(Policies.ChangeStaff)
            .WithSummary("Record that an employee has left (nothing is " +
                "deleted)")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);
        employees.MapGet("/{staffId}/payslips", PayslipsAsync)
            .RequireAuthorization(Policies.ReadPay)
            .WithSummary("Every payslip of one employee, oldest first")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound);
        employees.MapGet("/{staffId}/payslips/{month}", PayslipAsync)
            .RequireAuthorization(Policies.ReadPay)
            .WithSummary("One payslip")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound);

        app.MapGet("/api/departments", DepartmentsAsync)
            .RequireAuthorization(Policies.ReadStaff)
            .WithTags("Employees")
            .WithSummary("Every department, A to Z");
    }

    private static async Task<Results<Ok<PagedResponse<EmployeeListItemDto>>,
        ProblemHttpResult>> ListAsync([AsParameters] EmployeeQuery query,
        EmployeeService employees)
    {
        Result<Page<EmployeeSummary>> page = await employees.SearchAsync(
            query.Department, query.Search, query.Page, query.PageSize);
        return page.IsSuccess
            ? TypedResults.Ok(page.Value.ToResponse(query))
            : Problem(page.Error!);
    }

    private static async Task<Results<Ok<EmployeeDto>, ProblemHttpResult>>
        GetAsync(string staffId, EmployeeService employees)
    {
        Result<EmployeeProfile> found = await employees.FindAsync(staffId);
        return found.IsSuccess
            ? TypedResults.Ok(found.Value.ToDto())
            : Problem(found.Error!);
    }

    // 201 Created: the new record in the body, and its URL in the Location
    // header (made from the route named "GetEmployee")
    private static async Task<Results<CreatedAtRoute<EmployeeDto>,
        ProblemHttpResult>> CreateAsync(CreateEmployeeRequest request,
        EmployeeService employees)
    {
        Result<EmployeeProfile> added =
            await employees.AddAsync(request.ToNewEmployee());
        return added.IsSuccess
            ? TypedResults.CreatedAtRoute(added.Value.ToDto(), "GetEmployee",
                new { staffId = added.Value.StaffId })
            : Problem(added.Error!);
    }

    // 204 No Content: done, and nothing more to say
    private static async Task<Results<NoContent, ProblemHttpResult>>
        UpdateAsync(string staffId, UpdateEmployeeRequest request,
        EmployeeService employees)
    {
        Result<EmployeeProfile> updated =
            await employees.UpdateAsync(staffId, request.ToChanges());
        return updated.IsSuccess ? TypedResults.NoContent()
            : Problem(updated.Error!);
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> ExitAsync(
        string staffId, DateOnly lastDay, EmployeeService employees)
    {
        Result<EmployeeProfile> left =
            await employees.ExitAsync(staffId, lastDay);
        return left.IsSuccess ? TypedResults.NoContent() : Problem(left.Error!);
    }

    private static async Task<Results<Ok<List<PayslipDto>>, ProblemHttpResult>>
        PayslipsAsync(string staffId, EmployeeService employees)
    {
        Result<List<PayslipHistoryLine>> lines =
            await employees.PayslipsAsync(staffId);
        return lines.IsSuccess
            ? TypedResults.Ok(lines.Value.Select(l => l.ToDto()).ToList())
            : Problem(lines.Error!);
    }

    private static async Task<Results<Ok<PayslipDto>, ProblemHttpResult>>
        PayslipAsync(string staffId, string month, EmployeeService employees)
    {
        Result<PayPeriod> period = PayPeriod.Parse(month);
        if (!period.IsSuccess)
        {
            return Problem(period.Error!);
        }
        Result<PayslipHistoryLine> line =
            await employees.PayslipAsync(staffId, period.Value);
        return line.IsSuccess ? TypedResults.Ok(line.Value.ToDto())
            : Problem(line.Error!);
    }

    private static async Task<Ok<List<string>>> DepartmentsAsync(
        EmployeeService employees) =>
        TypedResults.Ok(await employees.DepartmentsAsync());

    // Which status code each kind of problem gets. The service only says
    // WHAT went wrong; choosing the HTTP answer is the web layer's job.
    public static int StatusFor(Error error) => error.Code switch
    {
        EmployeeService.MissingCode or EmployeeService.PayslipMissingCode =>
            StatusCodes.Status404NotFound,
        EmployeeService.ExistsCode or EmployeeService.ExitedCode
            or EmployeeService.PaidMonthCode =>
            StatusCodes.Status409Conflict,
        _ => StatusCodes.Status400BadRequest,
    };

    public static ProblemHttpResult Problem(Error error) =>
        TypedResults.Problem(statusCode: StatusFor(error), title: error.Message,
            extensions: new Dictionary<string, object?>
            {
                ["code"] = error.Code,
            });
}
