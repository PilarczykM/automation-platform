using Worktime.Domain.Errors;
using Worktime.Domain.Users;
using Worktime.Testing.Fakes;

namespace Worktime.Application.Tests;

public class AuthServiceTests
{
    private static async Task<(AuthService Service, InMemoryStore Store)> NewAuth()
    {
        var store = new InMemoryStore();
        var service = new AuthService(store.Users, new PlainHasher());
        await service.SeedDefaultUsers();
        return (service, store);
    }

    [Fact]
    public async Task Seed_CreatesAdminAndViewerWithHashedPasswords()
    {
        var (_, store) = await NewAuth();
        var admin = await store.Users.FindByLogin("admin");
        Assert.Equal(Roles.Admin, admin!.Role);
        Assert.StartsWith("plain:", admin.PasswordHash);
        Assert.Equal(Roles.Viewer, (await store.Users.FindByLogin("viewer"))!.Role);
    }

    [Fact]
    public async Task Seed_IsIdempotent()
    {
        var (service, _) = await NewAuth();
        await service.SeedDefaultUsers();
        await service.Login("admin", "admin123");
    }

    [Theory]
    [InlineData("admin", "admin123", Roles.Admin)]
    [InlineData("viewer", "viewer123", Roles.Viewer)]
    public async Task Login_WithValidCredentials(string login, string password, string role)
    {
        var (service, _) = await NewAuth();
        var u = await service.Login(login, password);
        Assert.Equal(role, u.Role);
        Assert.Equal(login, u.Login);
    }

    [Theory]
    [InlineData("admin", "wrong")]
    [InlineData("nobody", "admin123")]
    [InlineData("", "")]
    [InlineData("ADMIN", "admin123")]
    public async Task Login_InvalidCredentialsAreUnauthorized(string login, string password)
    {
        var (service, _) = await NewAuth();
        await Expect.Error(() => service.Login(login, password), ErrorKind.Unauthorized, ErrorCodes.InvalidCredentials, "");
    }

    [Fact]
    public async Task Reset_DelegatesToResetter()
    {
        var env = new TestEnv();
        await env.AddEmployee("EW-1");
        await new ResetService(env.Store).Reset();
        Assert.Empty(await env.Employees.List(null));
    }
}
