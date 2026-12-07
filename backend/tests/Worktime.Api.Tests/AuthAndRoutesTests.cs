using System.Net;
using Worktime.Api.Http;

namespace Worktime.Api.Tests;

public class AuthAndRoutesTests
{
    [Fact]
    public async Task Healthz_IsPublic()
    {
        await using var app = await TestApp.Start();
        var res = await app.Anonymous().Get("/healthz");
        Assert.Equal(HttpStatusCode.OK, res.Status);
        Assert.Equal("ok", res.Text);
    }

    [Fact]
    public async Task Healthz_NotReadyIs503()
    {
        await using var app = await TestApp.Start();
        app.Ready = false;
        var res = await app.Anonymous().Get("/healthz");
        Assert.Equal(HttpStatusCode.ServiceUnavailable, res.Status);
        Assert.Equal("not ready\n", res.Text);
    }

    [Fact]
    public async Task Login_ReturnsUserAndStartsSession()
    {
        await using var app = await TestApp.Start();
        var c = app.Anonymous();
        var res = await c.Json(HttpMethod.Post, "/api/auth/login", new { login = "admin", password = "admin123" });
        Assert.Equal(HttpStatusCode.OK, res.Status);
        Assert.Equal("{\"login\":\"admin\",\"role\":\"ADMIN\"}\n", res.Text);
        var me = await c.Get("/api/auth/me");
        Assert.Equal(HttpStatusCode.OK, me.Status);
        Assert.Equal("ADMIN", me.Object.GetProperty("role").GetString());
    }

    [Fact]
    public async Task Login_SetsSessionCookieAttributes()
    {
        await using var app = await TestApp.Start();
        var res = await app.Anonymous().Json(HttpMethod.Post, "/api/auth/login", new { login = "admin", password = "admin123" });
        var cookie = Assert.Single(res.Headers.GetValues("Set-Cookie")).ToLowerInvariant();
        Assert.StartsWith("session=", cookie);
        Assert.Contains("httponly", cookie);
        Assert.Contains("samesite=lax", cookie);
        Assert.Contains("path=/", cookie);
        Assert.Contains("max-age=43200", cookie);
        Assert.DoesNotContain("secure", cookie);
    }

    [Fact]
    public async Task Login_FieldNamesAreCaseInsensitive()
    {
        await using var app = await TestApp.Start();
        var res = await app.Anonymous().Json(HttpMethod.Post, "/api/auth/login", "{\"LOGIN\":\"admin\",\"Password\":\"admin123\"}");
        Assert.Equal(HttpStatusCode.OK, res.Status);
    }

    [Fact]
    public async Task Login_RenewsSessionToken()
    {
        await using var app = await TestApp.Start();
        var c = await app.Admin();
        var first = await c.Json(HttpMethod.Post, "/api/auth/login", new { login = "viewer", password = "viewer123" });
        Assert.Equal(HttpStatusCode.OK, first.Status);
        Assert.Equal("VIEWER", (await c.Get("/api/auth/me")).Object.GetProperty("role").GetString());
    }

    [Fact]
    public async Task Login_InvalidCredentialsIs401()
    {
        await using var app = await TestApp.Start();
        var res = await app.Anonymous().Json(HttpMethod.Post, "/api/auth/login", new { login = "admin", password = "nope" });
        Assert.Equal(HttpStatusCode.Unauthorized, res.Status);
        Assert.Equal("NIEPOPRAWNE_DANE_LOGOWANIA", res.ErrorCode);
        Assert.Equal("Nieprawidłowy login lub hasło.", res.Json.GetProperty("error").GetProperty("message").GetString());
    }

    [Theory]
    [InlineData("{not json")]
    [InlineData("")]
    [InlineData("[]")]
    [InlineData("{\"login\":\"admin\",\"extra\":1}")]
    [InlineData("{\"login\":5}")]
    public async Task Login_MalformedBodyIs400(string body)
    {
        await using var app = await TestApp.Start();
        var res = await app.Anonymous().Json(HttpMethod.Post, "/api/auth/login", body);
        Assert.Equal(HttpStatusCode.BadRequest, res.Status);
        Assert.Equal("NIEPOPRAWNE_ZADANIE", res.ErrorCode);
        Assert.Equal("", res.ErrorField);
    }

    [Fact]
    public async Task Login_TrailingDataAfterJsonIsIgnored()
    {
        await using var app = await TestApp.Start();
        var res = await app.Anonymous().Json(HttpMethod.Post, "/api/auth/login", "{\"login\":\"admin\",\"password\":\"admin123\"}garbage");
        Assert.Equal(HttpStatusCode.OK, res.Status);
    }

    [Fact]
    public async Task Me_U3_WithoutSessionIs401()
    {
        await using var app = await TestApp.Start();
        var res = await app.Anonymous().Get("/api/auth/me");
        Assert.Equal(HttpStatusCode.Unauthorized, res.Status);
        Assert.Equal("U3_NIEZALOGOWANY", res.ErrorCode);
    }

    [Fact]
    public async Task Logout_EndsSession()
    {
        await using var app = await TestApp.Start();
        var c = await app.Admin();
        Assert.Equal(HttpStatusCode.NoContent, (await c.Json(HttpMethod.Post, "/api/auth/logout", null)).Status);
        Assert.Equal(HttpStatusCode.Unauthorized, (await c.Get("/api/auth/me")).Status);
    }

    [Fact]
    public async Task Logout_WithoutSessionIs204()
    {
        await using var app = await TestApp.Start();
        Assert.Equal(HttpStatusCode.NoContent, (await app.Anonymous().Json(HttpMethod.Post, "/api/auth/logout", null)).Status);
    }

    [Theory]
    [InlineData("GET", "/api/nope")]
    [InlineData("PUT", "/api/employees")]
    [InlineData("DELETE", "/api/realizations/1")]
    [InlineData("GET", "/api/employees/")]
    public async Task UnknownApiPathOrMethodIsJson404(string method, string path)
    {
        await using var app = await TestApp.Start();
        var res = await (await app.Admin()).Request(new HttpMethod(method), path);
        Assert.Equal(HttpStatusCode.NotFound, res.Status);
        Assert.Equal("NIE_ZNALEZIONO", res.ErrorCode);
        Assert.Equal("Zasób nie istnieje.", res.Json.GetProperty("error").GetProperty("message").GetString());
    }

    [Fact]
    public async Task UnknownApiPathDoesNotRequireSession()
    {
        await using var app = await TestApp.Start();
        Assert.Equal(HttpStatusCode.NotFound, (await app.Anonymous().Get("/api/nope")).Status);
    }

    private static readonly HashSet<string> PublicWrites = ["POST /api/auth/login", "POST /api/auth/logout"];

    private static string ConcretePath(string pattern) => pattern.Replace("{id}", "1", StringComparison.Ordinal);

    [Fact]
    public async Task Routes_EveryNonGetRouteRequiresWriteAccess()
    {
        await using var app = await TestApp.Start(trainingMode: true);
        foreach (var r in app.Routes)
        {
            var key = $"{r.Method} {r.Pattern}";
            if (r.Method == "GET" || PublicWrites.Contains(key))
            {
                continue;
            }
            Assert.True(r.Access == Access.Write, $"{key} musi wymagać uprawnień zapisu");
        }
    }

    [Fact]
    public async Task Routes_U3_ProtectedRoutesReturn401WithoutSession()
    {
        await using var app = await TestApp.Start(trainingMode: true);
        foreach (var r in app.Routes.Where(r => r.Access != Access.Public))
        {
            var res = await app.Anonymous().Request(new HttpMethod(r.Method), ConcretePath(r.Pattern), "{}");
            Assert.True(res.Status == HttpStatusCode.Unauthorized, $"{r.Method} {r.Pattern}: {res.Status}");
            Assert.Equal("U3_NIEZALOGOWANY", res.ErrorCode);
        }
    }

    [Fact]
    public async Task Routes_U2_ViewerGets403OnEveryWriteRoute()
    {
        await using var app = await TestApp.Start(trainingMode: true);
        var viewer = await app.Viewer();
        var writeRoutes = app.Routes.Where(r => r.Access == Access.Write).ToList();
        Assert.NotEmpty(writeRoutes);
        foreach (var r in writeRoutes)
        {
            var res = await viewer.Request(new HttpMethod(r.Method), ConcretePath(r.Pattern), "{}");
            Assert.True(res.Status == HttpStatusCode.Forbidden, $"{r.Method} {r.Pattern}: {res.Text}");
            Assert.Equal("U2_BRAK_UPRAWNIEN", res.ErrorCode);
        }
    }

    [Fact]
    public async Task Routes_ViewerCanReadEverything()
    {
        await using var app = await TestApp.Start();
        var viewer = await app.Viewer();
        foreach (var path in new[] { "/api/employees", "/api/realizations", "/api/imports", "/api/auth/me" })
        {
            Assert.Equal(HttpStatusCode.OK, (await viewer.Get(path)).Status);
        }
    }

    [Fact]
    public async Task Reset_WithoutTrainingModeIs404()
    {
        await using var app = await TestApp.Start();
        var res = await (await app.Admin()).Json(HttpMethod.Post, "/api/test/reset", null);
        Assert.Equal(HttpStatusCode.NotFound, res.Status);
    }

    [Fact]
    public async Task Reset_InTrainingModeClearsDataAndKeepsUsers()
    {
        await using var app = await TestApp.Start(trainingMode: true);
        var admin = await app.Admin();
        await admin.CreateEmployee("EW-1");

        var res = await admin.Json(HttpMethod.Post, "/api/test/reset", null);

        Assert.Equal(HttpStatusCode.NoContent, res.Status);
        Assert.Empty((await admin.Get("/api/employees")).List);
        await app.Viewer();
        await admin.CreateEmployee("EW-1");
    }

    [Theory]
    [InlineData("cross-site", null, CrossOriginProtection.SecFetchSiteMessage)]
    [InlineData("same-site", null, CrossOriginProtection.SecFetchSiteMessage)]
    [InlineData(null, "http://evil.example", CrossOriginProtection.OriginMismatchMessage)]
    public async Task CrossOriginWritesAreRejected(string? secFetchSite, string? origin, string message)
    {
        await using var app = await TestApp.Start();
        var admin = await app.Admin();
        var headers = new List<(string, string)>();
        if (secFetchSite is not null)
        {
            headers.Add(("Sec-Fetch-Site", secFetchSite));
        }
        if (origin is not null)
        {
            headers.Add(("Origin", origin));
        }
        var res = await admin.Request(HttpMethod.Post, "/api/employees", "{}", "application/json", [.. headers]);
        Assert.Equal(HttpStatusCode.Forbidden, res.Status);
        Assert.Equal(message + "\n", res.Text);
    }

    [Theory]
    [InlineData("same-origin", null)]
    [InlineData("none", null)]
    [InlineData(null, "http://localhost")]
    public async Task SameOriginWritesAreAllowed(string? secFetchSite, string? origin)
    {
        await using var app = await TestApp.Start();
        var admin = await app.Admin();
        var headers = new List<(string, string)>();
        if (secFetchSite is not null)
        {
            headers.Add(("Sec-Fetch-Site", secFetchSite));
        }
        if (origin is not null)
        {
            headers.Add(("Origin", origin));
        }
        var res = await admin.Request(HttpMethod.Post, "/api/employees",
            "{\"registryNumber\":\"EW-1\",\"firstName\":\"A\",\"lastName\":\"B\"}", "application/json", [.. headers]);
        Assert.Equal(HttpStatusCode.Created, res.Status);
    }
}
