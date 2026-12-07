namespace Worktime.Domain.Errors;

public enum ErrorKind
{
    Validation = 1,
    NotFound,
    Conflict,
    Forbidden,
    Unauthorized,
}

public sealed class AppError : Exception
{
    public AppError(ErrorKind kind, string code, string field, string message) : base(message)
    {
        Kind = kind;
        Code = code;
        Field = field;
    }

    public ErrorKind Kind { get; }
    public string Code { get; }
    public string Field { get; }

    public static AppError Validation(string code, string field, string message) => new(ErrorKind.Validation, code, field, message);
    public static AppError NotFound(string code, string field, string message) => new(ErrorKind.NotFound, code, field, message);
    public static AppError Conflict(string code, string field, string message) => new(ErrorKind.Conflict, code, field, message);
    public static AppError Forbidden(string code, string message) => new(ErrorKind.Forbidden, code, "", message);
    public static AppError Unauthorized(string code, string message) => new(ErrorKind.Unauthorized, code, "", message);

    public AppError InField(string field) => new(Kind, Code, field, Message);
}
