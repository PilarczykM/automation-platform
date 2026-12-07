using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Worktime.Api.Hosting;
using Worktime.Api.Http;
using Worktime.Application;
using Worktime.Testing.Fakes;

namespace Worktime.Api.Tests;

public sealed class TestApp : IAsyncDisposable
{
    private readonly WebApplication _app;

    private TestApp(WebApplication app, InMemoryStore store, IReadOnlyList<ApiRoute> routes)
    {
        _app = app;
        Store = store;
        Routes = routes;
    }

    public InMemoryStore Store { get; }
    public IReadOnlyList<ApiRoute> Routes { get; }
    public bool Ready { get; set; } = true;

    public static async Task<TestApp> Start(bool trainingMode = false, Func<IEmployeeRepository, IEmployeeRepository>? employees = null)
    {
        var store = new InMemoryStore();
        var services = ApiServer.CreateServices(employees is null ? store.Employees : employees(store.Employees), store.Realizations, store.Imports, store.Users, store, store,
            new PlainHasher(), new FixedClock(new DateTimeOffset(2026, 10, 1, 9, 0, 0, TimeSpan.Zero)));
        await services.Auth.SeedDefaultUsers();
        TestApp? testApp = null;
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        var app = ApiServer.Build(builder, new ApiDependencies(services,
            _ => testApp!.Ready ? Task.CompletedTask : Task.FromException(new InvalidOperationException("db down")),
            trainingMode, TimeProvider.System));
        await app.StartAsync();
        testApp = new TestApp(app, store, ApiRoutes.All(services, trainingMode));
        return testApp;
    }

    public Client Anonymous() => new(_app.GetTestServer().CreateHandler());

    public async Task<Client> As(string login, string password)
    {
        var c = Anonymous();
        var res = await c.Json(HttpMethod.Post, "/api/auth/login", new { login, password });
        Assert.Equal(HttpStatusCode.OK, res.Status);
        return c;
    }

    public Task<Client> Admin() => As("admin", "admin123");

    public Task<Client> Viewer() => As("viewer", "viewer123");

    public async ValueTask DisposeAsync() => await _app.DisposeAsync();
}

public sealed record Response(HttpStatusCode Status, HttpResponseHeaders Headers, HttpContentHeaders? ContentHeaders, string Text)
{
    public JsonElement Json => JsonDocument.Parse(Text).RootElement;

    public JsonElement Object => Json;

    public List<JsonElement> List => Json.EnumerateArray().ToList();

    public string ErrorCode
    {
        get
        {
            var error = Json.GetProperty("error");
            Assert.False(string.IsNullOrEmpty(error.GetProperty("message").GetString()), $"błąd bez komunikatu: {Text}");
            return error.GetProperty("code").GetString()!;
        }
    }

    public string ErrorField =>
        Json.GetProperty("error").TryGetProperty("field", out var f) ? f.GetString()! : "";
}

public sealed class Client(HttpMessageHandler handler)
{
    private readonly HttpClient _http = new(handler) { BaseAddress = new Uri("http://localhost") };
    private string? _sessionCookie;

    public async Task<Response> Send(HttpRequestMessage request)
    {
        if (_sessionCookie is not null)
        {
            request.Headers.Add("Cookie", $"{SessionStore.CookieName}={_sessionCookie}");
        }
        using var res = await _http.SendAsync(request);
        if (res.Headers.TryGetValues("Set-Cookie", out var cookies))
        {
            foreach (var cookie in cookies)
            {
                var pair = cookie.Split(';', 2)[0].Split('=', 2);
                if (pair[0] == SessionStore.CookieName)
                {
                    _sessionCookie = pair[1].Length == 0 ? null : pair[1];
                }
            }
        }
        var text = await res.Content.ReadAsStringAsync();
        return new Response(res.StatusCode, res.Headers, res.Content.Headers, text);
    }

    public Task<Response> Request(HttpMethod method, string path, string? body = null, string contentType = "application/json", params (string Name, string Value)[] headers)
    {
        var req = new HttpRequestMessage(method, path);
        if (body is not null)
        {
            req.Content = new StringContent(body, Encoding.UTF8);
            req.Content.Headers.ContentType = MediaTypeHeaderValue.Parse(contentType);
        }
        foreach (var (name, value) in headers)
        {
            req.Headers.TryAddWithoutValidation(name, value);
        }
        return Send(req);
    }

    public Task<Response> Json(HttpMethod method, string path, object? body) =>
        Request(method, path, body switch
        {
            null => null,
            string s => s,
            _ => JsonSerializer.Serialize(body),
        });

    public Task<Response> Get(string path) => Request(HttpMethod.Get, path);

    public Task<Response> Upload(string path, string fileName, byte[] content)
    {
        var form = new MultipartFormDataContent();
        var file = new ByteArrayContent(content);
        form.Add(file, "file", fileName);
        return Send(new HttpRequestMessage(HttpMethod.Post, path) { Content = form });
    }

    public Task<Response> Upload(string path, string fileName, string content) =>
        Upload(path, fileName, Encoding.UTF8.GetBytes(content));

    public async Task<long> CreateEmployee(string reg, string card = "")
    {
        var res = await Json(HttpMethod.Post, "/api/employees",
            new { registryNumber = reg, rcpCardNumber = card, firstName = "Jan", lastName = "Kowalski" });
        Assert.Equal(HttpStatusCode.Created, res.Status);
        return res.Object.GetProperty("id").GetInt64();
    }

    public async Task<long> CreateRealization(long employeeId, string day)
    {
        var res = await Json(HttpMethod.Post, "/api/realizations",
            new { employeeId, date = day, planFrom = "08:00", planTo = "16:00" });
        Assert.Equal(HttpStatusCode.Created, res.Status);
        return res.List[0].GetProperty("id").GetInt64();
    }
}
