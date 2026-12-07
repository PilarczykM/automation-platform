using Worktime.Application;
using Worktime.Domain.Errors;
using Worktime.Domain.Users;

namespace Worktime.Api.Http;

public enum Access
{
    Public,
    Read,
    Write,
}

public sealed record ApiRequest(HttpContext Context, IReadOnlyDictionary<string, string> RouteValues, RequestSession Session)
{
    public HttpRequest Request => Context.Request;
    public CancellationToken Aborted => Context.RequestAborted;
    public string Id => RouteValues["id"];
}

public delegate Task ApiHandler(ApiRequest request);

public sealed record ApiRoute(string Method, string Pattern, Access Access, ApiHandler Handler)
{
    private readonly string[] _segments = Pattern.Split('/');

    public IReadOnlyDictionary<string, string>? Match(string method, string path)
    {
        var methodMatches = Method == method || (Method == HttpMethods.Get && HttpMethods.IsHead(method));
        if (!methodMatches)
        {
            return null;
        }
        var segments = path.Split('/');
        if (segments.Length != _segments.Length)
        {
            return null;
        }
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        for (var i = 0; i < segments.Length; i++)
        {
            var expected = _segments[i];
            if (expected.StartsWith('{') && expected.EndsWith('}'))
            {
                if (segments[i].Length == 0)
                {
                    return null;
                }
                values[expected[1..^1]] = segments[i];
            }
            else if (!string.Equals(expected, segments[i], StringComparison.Ordinal))
            {
                return null;
            }
        }
        return values;
    }
}

public sealed record ApiServices(
    EmployeeService Employees,
    RealizationService Realizations,
    ImportService Imports,
    AuthService Auth,
    ResetService Reset);

public static class ApiRoutes
{
    private static readonly Dictionary<string, JsonFieldType> LoginFields = new()
    {
        ["login"] = JsonFieldType.String,
        ["password"] = JsonFieldType.String,
    };

    private static readonly Dictionary<string, JsonFieldType> EmployeeFields = new()
    {
        ["registryNumber"] = JsonFieldType.String,
        ["rcpCardNumber"] = JsonFieldType.String,
        ["firstName"] = JsonFieldType.String,
        ["lastName"] = JsonFieldType.String,
    };

    private static readonly Dictionary<string, JsonFieldType> RealizationFields = new()
    {
        ["employeeId"] = JsonFieldType.Int64,
        ["date"] = JsonFieldType.String,
        ["dateFrom"] = JsonFieldType.String,
        ["dateTo"] = JsonFieldType.String,
        ["planFrom"] = JsonFieldType.String,
        ["planTo"] = JsonFieldType.String,
        ["actualFrom"] = JsonFieldType.String,
        ["actualTo"] = JsonFieldType.String,
        ["comment"] = JsonFieldType.String,
    };

    public static IReadOnlyList<ApiRoute> All(ApiServices s, bool trainingMode)
    {
        var routes = new List<ApiRoute>
        {
            new(HttpMethods.Post, "/api/auth/login", Access.Public, r => Login(s, r)),
            new(HttpMethods.Post, "/api/auth/logout", Access.Public, Logout),
            new(HttpMethods.Get, "/api/auth/me", Access.Read, Me),

            new(HttpMethods.Get, "/api/employees", Access.Read, r => ListEmployees(s, r)),
            new(HttpMethods.Post, "/api/employees", Access.Write, r => CreateEmployee(s, r)),
            new(HttpMethods.Get, "/api/employees/{id}", Access.Read, r => EmployeeAction(r, s.Employees.Get)),
            new(HttpMethods.Post, "/api/employees/{id}/activate", Access.Write, r => EmployeeAction(r, s.Employees.Activate)),
            new(HttpMethods.Post, "/api/employees/{id}/deactivate", Access.Write, r => EmployeeAction(r, s.Employees.Deactivate)),

            new(HttpMethods.Get, "/api/realizations", Access.Read, r => ListRealizations(s, r)),
            new(HttpMethods.Post, "/api/realizations", Access.Write, r => CreateRealization(s, r)),
            new(HttpMethods.Get, "/api/realizations/{id}", Access.Read, r => GetRealization(s, r)),
            new(HttpMethods.Patch, "/api/realizations/{id}", Access.Write, r => PatchRealization(s, r)),

            new(HttpMethods.Post, "/api/imports/realizations", Access.Write, r => ImportFile(r, s.Imports.ImportRealizations)),
            new(HttpMethods.Post, "/api/imports/work-time", Access.Write, r => ImportFile(r, s.Imports.ImportWorkTime)),
            new(HttpMethods.Get, "/api/imports", Access.Read, r => ListImports(s, r)),
            new(HttpMethods.Get, "/api/imports/{id}", Access.Read, r => GetImport(s, r)),
        };
        if (trainingMode)
        {
            routes.Add(new(HttpMethods.Post, "/api/test/reset", Access.Write, r => ResetData(s, r)));
        }
        return routes;
    }

    public static AppError? Authorize(Access access, Principal? principal)
    {
        if (access == Access.Public)
        {
            return null;
        }
        if (principal is null)
        {
            return AppError.Unauthorized(ErrorCodes.U3Unauthenticated, "Musisz się zalogować.");
        }
        if (access == Access.Write && !Roles.CanWrite(principal.Role))
        {
            return AppError.Forbidden(ErrorCodes.U2Forbidden, "Nie masz uprawnień do tej operacji.");
        }
        return null;
    }

    private static async Task Login(ApiServices s, ApiRequest r)
    {
        var body = await RequestInput.ReadObject(r.Request, LoginFields);
        var user = await s.Auth.Login(body.String("login"), body.String("password"), r.Aborted);
        r.Session.SignIn(new Principal(user.Login, user.Role));
        await Responses.WriteJson(r.Context, StatusCodes.Status200OK, new UserDto(user.Login, user.Role));
    }

    private static Task Logout(ApiRequest r)
    {
        r.Session.SignOut();
        Responses.NoContent(r.Context);
        return Task.CompletedTask;
    }

    private static Task Me(ApiRequest r)
    {
        var p = r.Session.Current!;
        return Responses.WriteJson(r.Context, StatusCodes.Status200OK, new UserDto(p.Login, p.Role));
    }

    private static async Task ListEmployees(ApiServices s, ApiRequest r)
    {
        var active = RequestInput.QueryBool(r.Request, "active");
        var employees = await s.Employees.List(active, r.Aborted);
        await Responses.WriteJson(r.Context, StatusCodes.Status200OK, employees.Select(EmployeeDto.From).ToList());
    }

    private static async Task CreateEmployee(ApiServices s, ApiRequest r)
    {
        var body = await RequestInput.ReadObject(r.Request, EmployeeFields);
        var e = await s.Employees.Create(new CreateEmployee(
            body.String("registryNumber"), body.String("rcpCardNumber"), body.String("firstName"), body.String("lastName")), r.Aborted);
        await Responses.WriteJson(r.Context, StatusCodes.Status201Created, EmployeeDto.From(e));
    }

    private static async Task EmployeeAction(ApiRequest r, Func<long, CancellationToken, Task<Domain.Employees.Employee>> action)
    {
        var id = RequestInput.PathId(r.Id, "Pracownik");
        var e = await action(id, r.Aborted);
        await Responses.WriteJson(r.Context, StatusCodes.Status200OK, EmployeeDto.From(e));
    }

    private static async Task ListRealizations(ApiServices s, ApiRequest r)
    {
        var employeeId = RequestInput.QueryInt64(r.Request, "employeeId");
        var items = await s.Realizations.List(new ListRealizations(
            employeeId, RequestInput.Query(r.Request, "from"), RequestInput.Query(r.Request, "to")), r.Aborted);
        await Responses.WriteJson(r.Context, StatusCodes.Status200OK, items.Select(RealizationDto.From).ToList());
    }

    private static async Task CreateRealization(ApiServices s, ApiRequest r)
    {
        var body = await RequestInput.ReadObject(r.Request, RealizationFields);
        var created = await s.Realizations.Create(new CreateRealization
        {
            EmployeeId = body.Int64("employeeId"),
            Date = body.String("date"),
            DateFrom = body.String("dateFrom"),
            DateTo = body.String("dateTo"),
            PlanFrom = body.String("planFrom"),
            PlanTo = body.String("planTo"),
            ActualFrom = body.String("actualFrom"),
            ActualTo = body.String("actualTo"),
            Comment = body.String("comment"),
        }, r.Aborted);
        await Responses.WriteJson(r.Context, StatusCodes.Status201Created, created.Select(c => RealizationDto.From(c, null)).ToList());
    }

    private static async Task GetRealization(ApiServices s, ApiRequest r)
    {
        var id = RequestInput.PathId(r.Id, "Realizacja");
        var item = await s.Realizations.GetItem(id, r.Aborted);
        await Responses.WriteJson(r.Context, StatusCodes.Status200OK, RealizationDto.From(item));
    }

    private static async Task PatchRealization(ApiServices s, ApiRequest r)
    {
        var id = RequestInput.PathId(r.Id, "Realizacja");
        var input = await RequestInput.ReadPatch(r.Request);
        await s.Realizations.Edit(id, input, r.Aborted);
        var item = await s.Realizations.GetItem(id, r.Aborted);
        await Responses.WriteJson(r.Context, StatusCodes.Status200OK, RealizationDto.From(item));
    }

    private static async Task ImportFile(ApiRequest r, Func<ImportFile, CancellationToken, Task<Domain.Importing.Import>> run)
    {
        var file = await RequestInput.ReadUpload(r.Request, r.Session.Current!.Login);
        var imp = await run(file, r.Aborted);
        await Responses.WriteJson(r.Context, StatusCodes.Status200OK, ImportDto.From(imp, withRows: true));
    }

    private static async Task ListImports(ApiServices s, ApiRequest r)
    {
        var imports = await s.Imports.List(r.Aborted);
        await Responses.WriteJson(r.Context, StatusCodes.Status200OK, imports.Select(i => ImportDto.From(i, withRows: false)).ToList());
    }

    private static async Task GetImport(ApiServices s, ApiRequest r)
    {
        var id = RequestInput.PathId(r.Id, "Import");
        var imp = await s.Imports.Get(id, r.Aborted);
        await Responses.WriteJson(r.Context, StatusCodes.Status200OK, ImportDto.From(imp, withRows: true));
    }

    private static async Task ResetData(ApiServices s, ApiRequest r)
    {
        await s.Reset.Reset(r.Aborted);
        Responses.NoContent(r.Context);
    }
}
