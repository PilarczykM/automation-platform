using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using Worktime.Application;
using Worktime.Domain.Calendar;
using Worktime.Domain.Employees;
using Worktime.Domain.Errors;
using Worktime.Domain.Importing;
using Worktime.Domain.Realizations;

namespace Worktime.Api.Http;

public sealed record UserDto(string Login, string Role);

public sealed record EmployeeDto(long Id, string RegistryNumber, string? RcpCardNumber, string FirstName, string LastName, bool Active)
{
    public static EmployeeDto From(Employee e) => new(
        e.Id, e.RegistryNumber.Value, e.RcpCardNumber.IsEmpty ? null : e.RcpCardNumber.Value, e.FirstName, e.LastName, e.Active);
}

public sealed record RealizationDto(
    long Id,
    long EmployeeId,
    string Date,
    string PlanFrom,
    string PlanTo,
    string? ActualFrom,
    string? ActualTo,
    string Comment,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] EmployeeDto? Employee)
{
    public static RealizationDto From(Realization r, Employee? e) => new(
        r.Id, r.EmployeeId, Dates.Format(r.Date), r.Plan.From.ToString(), r.Plan.To.ToString(),
        r.Actual?.From.ToString(), r.Actual?.To.ToString(), r.Comment, e is null ? null : EmployeeDto.From(e));

    public static RealizationDto From(RealizationItem item) => From(item.Realization, item.Employee);
}

public sealed record SummaryDto(int Total, int Ok, int Errors, int Skipped);

public sealed record RowDto(int Line, string Raw, string Status, string Message);

public sealed record ImportDto(
    long Id,
    string Kind,
    string FileName,
    string UserLogin,
    DateTime CreatedAt,
    SummaryDto Summary,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<RowDto>? Rows)
{
    public static ImportDto From(Import imp, bool withRows) => new(
        imp.Id, imp.Kind, imp.FileName, imp.UserLogin, imp.CreatedAt.UtcDateTime,
        new SummaryDto(imp.Summary.Total, imp.Summary.Ok, imp.Summary.Errors, imp.Summary.Skipped),
        withRows && imp.Rows is { Count: > 0 } rows ? rows.Select(r => new RowDto(r.Line, r.Raw, r.Status, r.Message)).ToList() : null);
}

public sealed record ErrorDetail(
    string Code,
    string Message,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Field = null);

public sealed record ErrorEnvelope(ErrorDetail Error);

public static class Responses
{
    public const string InternalErrorCode = "BLAD_SERWERA";
    public const string InternalErrorMessage = "Wystąpił nieoczekiwany błąd serwera.";

    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static int StatusFor(AppError e) => e.Kind switch
    {
        ErrorKind.Validation => StatusCodes.Status400BadRequest,
        ErrorKind.Unauthorized => StatusCodes.Status401Unauthorized,
        ErrorKind.Forbidden => StatusCodes.Status403Forbidden,
        ErrorKind.NotFound => StatusCodes.Status404NotFound,
        ErrorKind.Conflict => StatusCodes.Status409Conflict,
        _ => StatusCodes.Status500InternalServerError,
    };

    public static async Task WriteJson<T>(HttpContext context, int status, T value)
    {
        context.Response.StatusCode = status;
        context.Response.ContentType = "application/json; charset=utf-8";
        await JsonSerializer.SerializeAsync(context.Response.Body, value, Json, context.RequestAborted);
        await context.Response.WriteAsync("\n", context.RequestAborted);
    }

    public static Task WriteError(HttpContext context, AppError e) =>
        WriteJson(context, StatusFor(e), new ErrorEnvelope(new ErrorDetail(e.Code, e.Message, e.Field.Length == 0 ? null : e.Field)));

    public static Task WriteInternalError(HttpContext context) =>
        WriteJson(context, StatusCodes.Status500InternalServerError,
            new ErrorEnvelope(new ErrorDetail(InternalErrorCode, InternalErrorMessage)));

    public static void NoContent(HttpContext context) => context.Response.StatusCode = StatusCodes.Status204NoContent;
}
