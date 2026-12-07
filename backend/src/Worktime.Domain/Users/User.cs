namespace Worktime.Domain.Users;

public static class Roles
{
    public const string Admin = "ADMIN";
    public const string Viewer = "VIEWER";

    public static bool CanWrite(string? role) => role == Admin;

    public static string Parse(string s) => s is Admin or Viewer
        ? s
        : throw new FormatException($"unknown role \"{s}\"");
}

public sealed record User(long Id, string Login, string PasswordHash, string Role);

public sealed record UserSeed(string Login, string Password, string Role);

public static class DefaultUsers
{
    public static readonly IReadOnlyList<UserSeed> All =
    [
        new("admin", "admin123", Roles.Admin),
        new("viewer", "viewer123", Roles.Viewer),
    ];
}
