using Worktime.Domain.Errors;
using Worktime.Domain.Users;

namespace Worktime.Application;

public sealed class AuthService(IUserRepository users, IPasswordHasher hasher)
{
    public async Task SeedDefaultUsers(CancellationToken ct = default)
    {
        foreach (var seed in DefaultUsers.All)
        {
            var hash = hasher.Hash(seed.Password);
            await users.Upsert(new User(0, seed.Login, hash, seed.Role), ct);
        }
    }

    public async Task<User> Login(string login, string password, CancellationToken ct = default)
    {
        var u = await users.FindByLogin(login, ct);
        if (u is null || !hasher.Matches(u.PasswordHash, password))
        {
            throw AppError.Unauthorized(ErrorCodes.InvalidCredentials, "Nieprawidłowy login lub hasło.");
        }
        return u;
    }
}

public sealed class ResetService(IDataResetter resetter)
{
    public Task Reset(CancellationToken ct = default) => resetter.Reset(ct);
}
