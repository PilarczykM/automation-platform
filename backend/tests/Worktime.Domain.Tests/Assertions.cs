using Worktime.Domain.Errors;

namespace Worktime.Domain.Tests;

internal static class Expect
{
    public static AppError Validation(Action act, string code, string field)
    {
        var e = Assert.Throws<AppError>(act);
        Assert.Equal(ErrorKind.Validation, e.Kind);
        Assert.Equal(code, e.Code);
        Assert.Equal(field, e.Field);
        return e;
    }
}
