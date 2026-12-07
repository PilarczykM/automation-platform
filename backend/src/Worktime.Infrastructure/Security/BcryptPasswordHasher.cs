using Worktime.Application;

namespace Worktime.Infrastructure.Security;

public sealed class BcryptPasswordHasher(int workFactor = BcryptPasswordHasher.DefaultWorkFactor) : IPasswordHasher
{
    public const int DefaultWorkFactor = 10;

    public string Hash(string plain) => BCrypt.Net.BCrypt.HashPassword(plain, workFactor);

    public bool Matches(string hash, string plain)
    {
        try
        {
            return BCrypt.Net.BCrypt.Verify(plain, hash);
        }
        catch (BCrypt.Net.SaltParseException)
        {
            return false;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }
}
