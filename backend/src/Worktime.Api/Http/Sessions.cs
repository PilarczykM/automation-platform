using System.Collections.Concurrent;
using System.Security.Cryptography;

namespace Worktime.Api.Http;

public sealed record Principal(string Login, string Role);

public sealed class SessionStore(TimeProvider time)
{
    public const string CookieName = "session";
    public static readonly TimeSpan Lifetime = TimeSpan.FromHours(12);

    private sealed record Entry(Principal Principal, DateTimeOffset ExpiresAt);

    private readonly ConcurrentDictionary<string, Entry> _entries = new(StringComparer.Ordinal);

    public Principal? Find(string? token)
    {
        if (string.IsNullOrEmpty(token) || !_entries.TryGetValue(token, out var entry))
        {
            return null;
        }
        if (entry.ExpiresAt <= time.GetUtcNow())
        {
            _entries.TryRemove(token, out _);
            return null;
        }
        return entry.Principal;
    }

    public (string Token, DateTimeOffset ExpiresAt) Create(Principal principal)
    {
        var token = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        var expiresAt = time.GetUtcNow() + Lifetime;
        _entries[token] = new Entry(principal, expiresAt);
        return (token, expiresAt);
    }

    public void Destroy(string? token)
    {
        if (!string.IsNullOrEmpty(token))
        {
            _entries.TryRemove(token, out _);
        }
    }
}

public sealed class RequestSession(HttpContext context, SessionStore store)
{
    private readonly string? _token = context.Request.Cookies[SessionStore.CookieName];
    private Principal? _principal = store.Find(context.Request.Cookies[SessionStore.CookieName]);

    public Principal? Current => _principal;

    public void SignIn(Principal principal)
    {
        store.Destroy(_token);
        var (token, expiresAt) = store.Create(principal);
        _principal = principal;
        context.Response.Headers.CacheControl = "no-cache=\"Set-Cookie\"";
        context.Response.Cookies.Append(SessionStore.CookieName, token, new CookieOptions
        {
            Path = "/",
            HttpOnly = true,
            SameSite = SameSiteMode.Lax,
            Expires = expiresAt,
            MaxAge = SessionStore.Lifetime,
        });
    }

    public void SignOut()
    {
        store.Destroy(_token);
        _principal = null;
        context.Response.Headers.CacheControl = "no-cache=\"Set-Cookie\"";
        context.Response.Cookies.Append(SessionStore.CookieName, "", new CookieOptions
        {
            Path = "/",
            HttpOnly = true,
            SameSite = SameSiteMode.Lax,
            Expires = DateTimeOffset.UnixEpoch.AddSeconds(1),
            MaxAge = TimeSpan.Zero,
        });
    }
}
