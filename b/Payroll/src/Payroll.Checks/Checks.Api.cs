using System.Net;
using System.Net.Http.Json;
using System.Reflection;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Payroll.Domain;
using Payroll.Hosting;
using Payroll.Web;
using Payroll.Web.Contracts;

namespace Payroll.Checks;

// Known answers for Week 9 Track B: the employees resource, its DTOs and
// mappings, and the OpenAPI document. The web app is started for real and
// called like any client would; the checks then look at status codes,
// headers and JSON. They add ONE employee (SF015) to the checks' database.
public static partial class Checks
{
    private const string Joiner = "SF015";

    private static async Task Week9Async(string connectionString)
    {
        Section("Week 9: the directory behind the API");
        Searches();
        await DirectoryAsync(connectionString);
        Section("Week 9: REST - resources, verbs, status codes");
        LogCapture logs = new();
        WebApplication app = await StartWebAsync(Settings(connectionString),
            logs);
        try
        {
            using HttpClient http = Client(app);
            Routes(app);
            await ReadingAsync(http);
            await CreatingAsync(http);
            await ChangingAsync(http);
            await PayslipsAsync(http);
            Section("Week 9: DTOs and mapping");
            Mappings();
            await DtosOnTheWireAsync(http);
            Expect("Changes are logged by staff id, never by name", "104 105 106 ",
                () => string.Join(' ', logs.Records
                    .Where(r => r.EventId is >= 104 and <= 106)
                    .Select(r => r.EventId).Distinct()) + " " +
                    string.Join(' ', logs.Records.Select(r => r.Text)
                        .Where(t => t.Contains("Fatima"))));
        }
        finally
        {
            await app.StopAsync();
            await app.DisposeAsync();
        }
        Section("Week 9: OpenAPI, Swagger and Postman");
        await OpenApiAsync(connectionString);
        PostmanCollection();
        ApiLayers();
        Section("Week 9: your own check");
        await MyApiCheckAsync(connectionString);
    }

    private static void Searches()
    {
        Expect("EmployeeSearch: page 0 is refused", "search.page",
            () => EmployeeSearch.Create(null, null, page: 0).Error?.Code);
        Expect("EmployeeSearch: 51 a page is refused", "search.pageSize",
            () => EmployeeSearch.Create(null, null, 1, 51).Error?.Code);
        Expect("Staff ids: SF001 yes; sf001, SF01, SF0011 no",
            "True False False False",
            () => string.Join(' ', new[] { "SF001", "sf001", "SF01", "SF0011" }
                .Select(StaffId.IsValid)));
    }

    // EmployeeService and the directory, without HTTP (TODOs 1 and 2)
    private static async Task DirectoryAsync(string connectionString)
    {
        ServiceCollection services = new();
        services.AddLogging();
        services.AddPayroll(Settings(connectionString));
        await using ServiceProvider provider = Provider(services, false);

        async Task<Page<EmployeeSummary>> SearchAsync(string? department,
            string? text, int page = 1)
        {
            await using AsyncServiceScope scope = provider.CreateAsyncScope();
            return (await scope.ServiceProvider
                .GetRequiredService<EmployeeService>()
                .SearchAsync(department, text, page)).Value;
        }

        await ExpectAsync("Warehouse only: 7 people", 7,
            async () => (await SearchAsync("Warehouse", null)).TotalCount);
        await ExpectAsync("Search 'ade': part of a name",
            "Bisi Alade, Kunle Adebayo, Ngozi Adeyemi",
            async () => string.Join(", ", (await SearchAsync(null, "ade"))
                .Items.Select(e => e.Name)));
        await ExpectAsync("Search 'CW00': the start of a staff id", 7,
            async () => (await SearchAsync(null, "CW00")).TotalCount);
        await ExpectAsync("Everyone: 20 people, 10 on page 1", "20 10",
            async () =>
            {
                Page<EmployeeSummary> p = await SearchAsync(null, null);
                return $"{p.TotalCount} {p.Items.Count}";
            });
        await ExpectAsync("Page 2 is the other 10, ordered by name",
            "10 Musa Bello",
            async () =>
            {
                Page<EmployeeSummary> p = await SearchAsync(null, null, 2);
                return $"{p.Items.Count} {p.Items[3].Name}";
            });
    }

    // The route table, read from the running app: METHOD template
    private static void Routes(WebApplication app)
    {
        List<string> routes = app.Services
            .GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Where(e => e.RoutePattern.RawText!.Contains("employees"))
            .Select(e => $"{e.Metadata.GetMetadata<IHttpMethodMetadata>()?
                .HttpMethods.FirstOrDefault()} {e.RoutePattern.RawText}")
            .ToList();
        string[] expected =
        [
            "GET /api/employees/", "POST /api/employees/",
            "GET /api/employees/{staffId}", "PUT /api/employees/{staffId}",
            "DELETE /api/employees/{staffId}",
            "GET /api/employees/{staffId}/payslips",
            "GET /api/employees/{staffId}/payslips/{month}",
        ];
        Expect("The employees resource: 7 routes, one URL per thing", "(none)",
            () => Problems(expected.Where(e => !routes.Contains(e))));
    }

    private static async Task ReadingAsync(HttpClient http)
    {
        await ExpectAsync("GET /api/employees: 200, 10 of 20, 2 pages",
            "200 10 20 2",
            async () =>
            {
                (int status, JsonElement body) = await CallAsync(http,
                    HttpMethod.Get, "/api/employees");
                return $"{status} {body.GetProperty("items").GetArrayLength()} " +
                    $"{body.GetProperty("totalCount")} " +
                    $"{body.GetProperty("totalPages")}";
            });
        await ExpectAsync("?department=Warehouse&pageSize=5: Next keeps both",
            "/api/employees?department=Warehouse&page=2&pageSize=5",
            async () => (await CallAsync(http, HttpMethod.Get,
                "/api/employees?department=Warehouse&pageSize=5")).Body
                .GetProperty("next").GetString());
        await ExpectAsync("?search=ade: 3 people", 3,
            async () => (await CallAsync(http, HttpMethod.Get,
                "/api/employees?search=ade")).Body
                .GetProperty("totalCount").GetInt32());
        await ExpectAsync("?page=0: 400, a validation problem for page",
            "400 page",
            async () =>
            {
                (int status, JsonElement body) = await CallAsync(http,
                    HttpMethod.Get, "/api/employees?page=0");
                return $"{status} " + string.Join(',', body
                    .GetProperty("errors").EnumerateObject()
                    .Select(e => e.Name.ToLowerInvariant()));
            });
        await ExpectAsync("GET /api/employees/SF001: 200 Amaka Obi",
            "200 Amaka Obi",
            async () =>
            {
                (int status, JsonElement body) = await CallAsync(http,
                    HttpMethod.Get, "/api/employees/SF001");
                return $"{status} {body.GetProperty("name")}";
            });
        await ExpectAsync("GET /api/employees/SF999: 404 employee.missing",
            "404 employee.missing",
            async () => await StatusAndCodeAsync(http, HttpMethod.Get,
                "/api/employees/SF999"));
        await ExpectAsync("GET /api/employees/sf001: 400 employee.id",
            "400 employee.id",
            async () => await StatusAndCodeAsync(http, HttpMethod.Get,
                "/api/employees/sf001"));
    }

    private static async Task CreatingAsync(HttpClient http)
    {
        await ExpectAsync("POST: 201 Created, Location names the new record",
            $"201 /api/employees/{Joiner} Active",
            async () =>
            {
                using HttpResponseMessage r = await http.PostAsJsonAsync(
                    "/api/employees", NewSalaried(Joiner, "2027-04-01"));
                JsonElement body = await r.Content
                    .ReadFromJsonAsync<JsonElement>();
                return $"{(int)r.StatusCode} " +
                    $"{r.Headers.Location?.AbsolutePath} " +
                    $"{body.GetProperty("status")}";
            });
        await ExpectAsync("POST the same staff id again: 409 employee.exists",
            "409 employee.exists",
            async () => await StatusAndCodeAsync(http, HttpMethod.Post,
                "/api/employees", NewSalaried(Joiner, "2027-04-01")));
        await ExpectAsync("POST a hire date in a paid month: 409 month.paid",
            "409 month.paid",
            async () => await StatusAndCodeAsync(http, HttpMethod.Post,
                "/api/employees", NewSalaried("SF016", "2027-03-15")));
        await ExpectAsync("POST an unknown department: 400 department.unknown",
            "400 department.unknown",
            async () => await StatusAndCodeAsync(http, HttpMethod.Post,
                "/api/employees", NewSalaried("SF016", "2027-04-01") with
                {
                    Department = "Kitchen",
                }));
        await ExpectAsync("POST bad fields: 400 listing each one",
            "HireDate,Kind,StaffId",
            async () =>
            {
                (_, JsonElement body) = await CallAsync(http, HttpMethod.Post,
                    "/api/employees", new
                    {
                        staffId = "sf16",
                        name = "Uche Obi",
                        department = "Sales",
                        kind = "Weekly",
                    });
                return string.Join(',', body.GetProperty("errors")
                    .EnumerateObject().Select(e => e.Name).Order());
            });
        await ExpectAsync("POST a casual worker with a salary: 400 (Validate)",
            "400 DailyRate",
            async () =>
            {
                (int status, JsonElement body) = await CallAsync(http,
                    HttpMethod.Post, "/api/employees",
                    NewSalaried("CW010", "2027-04-01") with { Kind = "Daily" });
                return $"{status} " + string.Join(',', body
                    .GetProperty("errors").EnumerateObject()
                    .Select(e => e.Name));
            });
        await ExpectAsync("POST a field the API does not offer: 400", 400,
            async () => (await CallAsync(http, HttpMethod.Post,
                "/api/employees", new
                {
                    staffId = "SF016", name = "Uche Obi", department = "Sales",
                    kind = "Daily", hireDate = "2027-04-01", annualRent = 0,
                    dailyRate = 5000, status = "Exited",
                })).Status);
    }

    private static async Task ChangingAsync(HttpClient http)
    {
        var correction = new
        {
            name = "Fatima Garba-Bello", department = "HR", annualRent = 600000,
        };
        await ExpectAsync("PUT: 204, and GET shows the change",
            "204 Fatima Garba-Bello HR",
            async () =>
            {
                int status = (await CallAsync(http, HttpMethod.Put,
                    $"/api/employees/{Joiner}", correction)).Status;
                JsonElement e = (await CallAsync(http, HttpMethod.Get,
                    $"/api/employees/{Joiner}")).Body;
                return $"{status} {e.GetProperty("name")} " +
                    $"{e.GetProperty("department")}";
            });
        await ExpectAsync("PUT with fields missing: 400", 400,
            async () => (await CallAsync(http, HttpMethod.Put,
                $"/api/employees/{Joiner}", new { name = "Fatima" })).Status);
        await ExpectAsync("PUT someone who does not exist: 404", 404,
            async () => (await CallAsync(http, HttpMethod.Put,
                "/api/employees/SF099", correction)).Status);
        await ExpectAsync("DELETE with no lastDay: 400", 400,
            async () => (await CallAsync(http, HttpMethod.Delete,
                $"/api/employees/{Joiner}")).Status);
        await ExpectAsync("DELETE in a month already paid: 409 month.paid",
            "409 month.paid",
            async () => await StatusAndCodeAsync(http, HttpMethod.Delete,
                "/api/employees/SF001?lastDay=2027-03-15"));
        await ExpectAsync("DELETE before the hire date: 400 employee.exitDate",
            "400 employee.exitDate",
            async () => await StatusAndCodeAsync(http, HttpMethod.Delete,
                $"/api/employees/{Joiner}?lastDay=2027-03-31"));
        await ExpectAsync("DELETE: 204, and the record stays, marked Exited",
            "204 200 Exited 2027-04-30",
            async () =>
            {
                int status = (await CallAsync(http, HttpMethod.Delete,
                    $"/api/employees/{Joiner}?lastDay=2027-04-30")).Status;
                (int got, JsonElement e) = await CallAsync(http,
                    HttpMethod.Get, $"/api/employees/{Joiner}");
                return $"{status} {got} {e.GetProperty("status")} " +
                    $"{e.GetProperty("exitDate")}";
            });
        await ExpectAsync("DELETE again: 409 employee.exited",
            "409 employee.exited",
            async () => await StatusAndCodeAsync(http, HttpMethod.Delete,
                $"/api/employees/{Joiner}?lastDay=2027-04-30"));
        await ExpectAsync("PUT someone who has left: 409", 409,
            async () => (await CallAsync(http, HttpMethod.Put,
                $"/api/employees/{Joiner}", correction)).Status);
    }

    private static async Task PayslipsAsync(HttpClient http)
    {
        await ExpectAsync("GET SF001/payslips: 3 months, oldest first",
            "2027-01 2027-02 2027-03",
            async () => string.Join(' ', (await CallAsync(http, HttpMethod.Get,
                "/api/employees/SF001/payslips")).Body.EnumerateArray()
                .Select(p => p.GetProperty("month").GetString())));
        await ExpectAsync("GET SF001/payslips/2027-03: net 335,935.00",
            335_935.00m,
            async () => (await CallAsync(http, HttpMethod.Get,
                "/api/employees/SF001/payslips/2027-03")).Body
                .GetProperty("net").GetDecimal());
        await ExpectAsync("A month with no payslip: 404 payslip.missing",
            "404 payslip.missing",
            async () => await StatusAndCodeAsync(http, HttpMethod.Get,
                "/api/employees/SF014/payslips/2027-01"));
        await ExpectAsync("A badly-written month: 400 period.format",
            "400 period.format",
            async () => await StatusAndCodeAsync(http, HttpMethod.Get,
                "/api/employees/SF001/payslips/27-1"));
    }

    private static void Mappings()
    {
        EmployeeProfile amaka = new("SF001", "Amaka Obi", "Finance",
            "Salaried", "Active", new DateOnly(2023, 3, 1), null, 1_800_000m,
            new SalaryDetails(new DateOnly(2023, 3, 1), 250_000m, 100_000m,
                50_000m, 20_000m, true), null);
        EmployeeProfile sunday = new("CW001", "Sunday Okon", "Warehouse",
            "Daily", "Active", new DateOnly(2025, 11, 3), null, 0m, null,
            new DailyRateDetails(new DateOnly(2025, 11, 3), 6_500m));

        Expect("Salaried pay maps to 'monthly', the four parts added up",
            "monthly 420000 True",
            () =>
            {
                PayDto pay = amaka.ToDto().Pay!;
                return $"{pay.Basis} {pay.Amount:0} {pay.JoinsNhf}";
            });
        Expect("Casual pay maps to 'daily', with no NHF answer",
            "daily 6500 null",
            () =>
            {
                PayDto pay = sunday.ToDto().Pay!;
                return $"{pay.Basis} {pay.Amount:0} " +
                    $"{pay.JoinsNhf?.ToString() ?? "null"}";
            });
        Expect("No pay on record maps to null", null,
            () => (sunday with { DailyRate = null }).ToDto().Pay);
        Expect("The DTO carries its links",
            "/api/employees/SF001 /api/employees/SF001/payslips",
            () => $"{amaka.ToDto().Links.Self} {amaka.ToDto().Links.Payslips}");
        Expect("PayslipDto leaves out the employer's pension", false,
            () => typeof(PayslipDto).GetProperty("EmployerPension") is not null);
        Expect("Paging links: none before page 1, escaped filters after",
            "null /api/employees?department=R%26D&page=2&pageSize=1",
            () =>
            {
                Page<EmployeeSummary> page = new([], 1, 1, 3);
                PagedResponse<EmployeeListItemDto> r = page.ToResponse(
                    new EmployeeQuery("R&D", null, 1, 1));
                return $"{r.Previous ?? "null"} {r.Next}";
            });
        Expect("Request -> NewEmployee: trimmed, salary from the hire date",
            "Fatima Garba 2027-04-01 320000",
            () =>
            {
                NewEmployee n = (NewSalaried(Joiner, "2027-04-01") with
                {
                    Name = "  Fatima Garba ",
                }).ToNewEmployee();
                return $"{n.Name} {n.Salary!.EffectiveFrom:yyyy-MM-dd} " +
                    $"{n.Salary.Monthly:0}";
            });
        Expect("No DTO exposes a Domain or Data type", "(none)",
            () => Problems(typeof(EmployeeDto).Assembly.GetTypes()
                .Where(t => t.Namespace == "Payroll.Web.Contracts")
                .SelectMany(t => t.GetProperties())
                .Where(p => Exposes(p.PropertyType))
                .Select(p => $"{p.DeclaringType!.Name}.{p.Name}")));
    }

    private static async Task DtosOnTheWireAsync(HttpClient http)
    {
        await ExpectAsync("The JSON is camelCase, the DTO's fields only",
            "staffId,name,department,kind,status,hireDate,exitDate," +
            "annualRent,pay,links",
            async () => string.Join(',', (await CallAsync(http, HttpMethod.Get,
                "/api/employees/SF001")).Body.EnumerateObject()
                .Select(p => p.Name)));
        await ExpectAsync("Errors are ProblemDetails (application/problem+json)",
            "application/problem+json",
            async () =>
            {
                using HttpResponseMessage r =
                    await http.GetAsync("/api/employees/SF999");
                return r.Content.Headers.ContentType?.MediaType;
            });
    }

    private static async Task OpenApiAsync(string connectionString)
    {
        WebApplication dev = await StartWebAsync(Settings(connectionString),
            null, "Development");
        try
        {
            using HttpClient http = Client(dev);
            JsonElement doc = (await CallAsync(http, HttpMethod.Get,
                "/openapi/v1.json")).Body;
            // Read inside each check: before TODO 9 there is no document,
            // and each check should fail on its own, not stop the rest
            JsonElement Paths() => doc.GetProperty("paths");
            Expect("Development: /openapi/v1.json describes the API",
                "Sahel Fresh Foods Payroll API",
                () => doc.GetProperty("info").GetProperty("title").GetString());
            Expect("Every employees operation is in the document", 7,
                () => Paths().EnumerateObject()
                    .Where(p => p.Name.StartsWith("/api/employees"))
                    .Sum(p => p.Value.EnumerateObject().Count()));
            // (401 and 403: Week 10's sign-in and roles)
            Expect("POST lists 201, 400 and 409", "201 400 401 403 409",
                () => Responses(Paths(), "/api/employees", "post"));
            Expect("DELETE lists 204, 400, 404 and 409",
                "204 400 401 403 404 409",
                () => Responses(Paths(), "/api/employees/{staffId}", "delete"));
            Expect("Every employees operation has a summary", "(none)",
                () => Problems(Paths().EnumerateObject()
                    .Where(p => p.Name.StartsWith("/api/employees"))
                    .SelectMany(p => p.Value.EnumerateObject()
                        .Where(o => !o.Value.TryGetProperty("summary", out _))
                        .Select(o => $"{o.Name} {p.Name}"))));
            Expect("The schemas are the DTOs, not domain records", "(none)",
                () => Problems(doc.GetProperty("components")
                    .GetProperty("schemas").EnumerateObject()
                    .Select(s => s.Name)
                    .Where(n => n is "EmployeeProfile" or "EmployeeSummary"
                        or "PayslipHistoryLine" or "NewEmployee")));
            await ExpectAsync("Development: Swagger UI at /swagger", 200,
                async () => (await CallAsync(http, HttpMethod.Get,
                    "/swagger/index.html", raw: true)).Status);
        }
        finally
        {
            await dev.StopAsync();
            await dev.DisposeAsync();
        }
        WebApplication prod = await StartWebAsync(Settings(connectionString),
            null);
        try
        {
            using HttpClient http = Client(prod);
            await ExpectAsync("Production: no OpenAPI document, no Swagger UI",
                "404 404",
                async () =>
                    $"{(await CallAsync(http, HttpMethod.Get,
                        "/openapi/v1.json", raw: true)).Status} " +
                    $"{(await CallAsync(http, HttpMethod.Get,
                        "/swagger/index.html", raw: true)).Status}");
        }
        finally
        {
            await prod.StopAsync();
            await prod.DisposeAsync();
        }
    }

    // postman/SahelPayroll.postman_collection.json, in the repository
    private static void PostmanCollection()
    {
        string file = Path.Combine(Path.GetDirectoryName(SamplesFolder())!,
            "..", "..", "postman", "SahelPayroll.postman_collection.json");
        List<JsonElement> requests = [];
        void Collect(JsonElement items)
        {
            foreach (JsonElement item in items.EnumerateArray())
            {
                if (item.TryGetProperty("item", out JsonElement inner))
                {
                    Collect(inner);
                }
                else
                {
                    requests.Add(item);
                }
            }
        }
        Expect("The Postman collection is in postman/", true,
            () => File.Exists(file));
        if (!File.Exists(file))
        {
            return;
        }
        Collect(JsonDocument.Parse(File.ReadAllText(file)).RootElement
            .GetProperty("item"));
        Expect("It has 18 requests or more", true, () => requests.Count >= 18);
        Expect("Every request has a test (pm.test), none left as TODO",
            "(none)",
            () => Problems(requests
                .Where(r => !r.ToString().Contains("pm.test(")
                    || r.ToString().Contains("TODO"))
                .Select(r => r.GetProperty("name").GetString()!)));
        Expect("The base URL is a variable, not typed into each request",
            "(none)",
            () => Problems(requests
                .Select(r => r.GetProperty("request").GetProperty("url")
                    .GetProperty("raw").GetString()!)
                .Where(u => !u.StartsWith("{{baseUrl}}"))));
    }

    private static void ApiLayers()
    {
        Section("Week 9: the layers still hold");
        Expect("EmployeeService asks only for ports and a logger", "(none)",
            () => Problems(typeof(EmployeeService).GetConstructors()
                .SelectMany(c => c.GetParameters())
                .Select(p => p.ParameterType)
                .Where(t => t.Assembly != DomainCode && !t.Assembly
                    .GetName().Name!.StartsWith("Microsoft.Extensions"))
                .Select(t => t.Name)));
        Expect("The rules are in Hosting: the endpoints never ask a port",
            "(none)",
            () => Problems(typeof(EmployeeEndpoints)
                .GetMethods(BindingFlags.NonPublic | BindingFlags.Static)
                .SelectMany(m => m.GetParameters())
                .Where(p => p.ParameterType.IsInterface &&
                    p.ParameterType.Assembly == DomainCode)
                .Select(p => p.ParameterType.Name)));
    }

    // TODO 10: add one check of your own for the API (MyApiCheckAsync)
    private static async Task MyApiCheckAsync(string connectionString)
    {
        WebApplication app = await StartWebAsync(Settings(connectionString),
            null);
        try
        {
            using HttpClient http = Client(app);
            await ExpectAsync("MyApiCheck: /api/departments lists 5", 5,
                async () => (await CallAsync(http, HttpMethod.Get,
                    "/api/departments")).Body.GetArrayLength());
        }
        finally
        {
            await app.StopAsync();
            await app.DisposeAsync();
        }
    }

    // ---- helpers ----

    private static CreateEmployeeRequest NewSalaried(string staffId,
        string hireDate) =>
        new(staffId, "Fatima Garba", "Sales", "Salaried",
            DateOnly.Parse(hireDate), 0m,
            new SalaryRequest(200_000m, 80_000m, 40_000m, 0m, true), null);

    // A Domain or Data type, or a list of one
    private static bool Exposes(Type type) =>
        type.Assembly == DomainCode || type.Assembly == DataCode ||
        (type.IsGenericType && type.GetGenericArguments().Any(Exposes));

    // Sends a request; the status and the JSON body (or an empty element)
    private static async Task<(int Status, JsonElement Body)> CallAsync(
        HttpClient http, HttpMethod method, string url, object? body = null,
        bool raw = false)
    {
        using HttpRequestMessage request = new(method, url);
        if (body is not null)
        {
            request.Content = JsonContent.Create(body, body.GetType());
        }
        using HttpResponseMessage r = await http.SendAsync(request);
        string text = await r.Content.ReadAsStringAsync();
        JsonElement json = raw || text.Length == 0
            ? default
            : JsonSerializer.Deserialize<JsonElement>(text);
        return ((int)r.StatusCode, json);
    }

    // "404 employee.missing": the status and the ProblemDetails' code
    private static async Task<string> StatusAndCodeAsync(HttpClient http,
        HttpMethod method, string url, object? body = null)
    {
        (int status, JsonElement json) = await CallAsync(http, method, url,
            body);
        string code = json.ValueKind == JsonValueKind.Object &&
            json.TryGetProperty("code", out JsonElement c)
            ? c.GetString()! : "(no code)";
        return $"{status} {code}";
    }

    private static string Responses(JsonElement paths, string path,
        string method) =>
        string.Join(' ', paths.GetProperty(path).GetProperty(method)
            .GetProperty("responses").EnumerateObject().Select(r => r.Name)
            .Order());
}
