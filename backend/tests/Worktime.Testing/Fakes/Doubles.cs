using Worktime.Application;

namespace Worktime.Testing.Fakes;

public sealed class FixedClock(DateTimeOffset now) : IClock
{
    public DateTimeOffset Now { get; set; } = now;
}

public sealed class PlainHasher : IPasswordHasher
{
    public string Hash(string plain) => "plain:" + plain;
    public bool Matches(string hash, string plain) => hash == "plain:" + plain;
}
