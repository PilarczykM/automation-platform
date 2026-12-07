using System.Diagnostics;
using Worktime.Api.Http;
using Worktime.Application;

namespace Worktime.Api.Hosting;

public sealed record ApiDependencies(ApiServices Services, Func<CancellationToken, Task> Ready, bool TrainingMode, TimeProvider Time);

public static class ApiServer
{
    public static WebApplication Build(WebApplicationBuilder builder, ApiDependencies deps)
    {
        builder.WebHost.ConfigureKestrel(o =>
        {
            o.AddServerHeader = false;
            o.Limits.RequestHeadersTimeout = TimeSpan.FromSeconds(10);
        });
        builder.Services.Configure<HostOptions>(o => o.ShutdownTimeout = TimeSpan.FromSeconds(10));
        builder.Services.AddSingleton(new SessionStore(deps.Time));
        builder.Services.AddSingleton(sp => new ApiDispatcher(
            ApiRoutes.All(deps.Services, deps.TrainingMode),
            sp.GetRequiredService<SessionStore>(),
            sp.GetRequiredService<ILogger<ApiDispatcher>>()));

        var app = builder.Build();
        var requestLogger = app.Services.GetRequiredService<ILoggerFactory>().CreateLogger("request");

        app.Use(async (context, next) =>
        {
            var started = Stopwatch.GetTimestamp();
            context.Response.OnStarting(() =>
            {
                context.Response.Headers.Append("Vary", "Cookie");
                return Task.CompletedTask;
            });
            await next(context);
            if (context.Request.Path != "/healthz")
            {
                requestLogger.LogInformation("{Method} {Path} {Status} {Duration}ms", context.Request.Method,
                    context.Request.Path.Value, context.Response.StatusCode, Stopwatch.GetElapsedTime(started).TotalMilliseconds.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture));
            }
        });
        app.UseMiddleware<CrossOriginProtection>();

        var dispatcher = app.Services.GetRequiredService<ApiDispatcher>();
        app.Use(async (context, next) =>
        {
            var path = context.Request.Path.Value ?? "";
            if (path.StartsWith(ApiDispatcher.ApiPrefix, StringComparison.Ordinal))
            {
                await dispatcher.Handle(context);
                return;
            }
            if (path == "/healthz" && (HttpMethods.IsGet(context.Request.Method) || HttpMethods.IsHead(context.Request.Method)))
            {
                await Healthz(context, deps.Ready);
                return;
            }
            await next(context);
        });
        return app;
    }

    private static async Task Healthz(HttpContext context, Func<CancellationToken, Task> ready)
    {
        context.Response.ContentType = "text/plain; charset=utf-8";
        try
        {
            await ready(context.RequestAborted);
        }
        catch (Exception) when (!context.RequestAborted.IsCancellationRequested)
        {
            context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
            await context.Response.WriteAsync("not ready\n");
            return;
        }
        await context.Response.WriteAsync("ok");
    }

    public static ApiServices CreateServices(
        IEmployeeRepository employees,
        IRealizationRepository realizations,
        IImportRepository imports,
        IUserRepository users,
        ITxManager tx,
        IDataResetter resetter,
        IPasswordHasher hasher,
        IClock clock) => new(
            new EmployeeService(employees, tx),
            new RealizationService(employees, realizations, tx),
            new ImportService(employees, realizations, imports, tx, clock),
            new AuthService(users, hasher),
            new ResetService(resetter));
}
