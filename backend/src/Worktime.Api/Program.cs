using Worktime.Api.Hosting;
using Worktime.Application;
using Worktime.Infrastructure.Postgres;
using Worktime.Infrastructure.Security;

if (args.Length > 0 && args[0] == HealthcheckCommand.Name)
{
    return await HealthcheckCommand.Run();
}

AppConfig config;
try
{
    config = AppConfig.Load(Environment.GetEnvironmentVariable);
}
catch (ConfigurationException e)
{
    await Console.Error.WriteLineAsync($"fatal: {e.Message}");
    return 1;
}

var builder = WebApplication.CreateBuilder(new WebApplicationOptions { Args = args, ContentRootPath = AppContext.BaseDirectory });
builder.WebHost.UseUrls($"http://0.0.0.0:{config.Port}");

var db = await PostgresDatabase.Connect(ConnectionStrings.FromDatabaseUrl(config.DatabaseUrl), attempts: 30, delay: TimeSpan.FromSeconds(1));
await db.Migrate();

var services = ApiServer.CreateServices(
    db.Employees, db.Realizations, db.Imports, db.Users, db, db, new BcryptPasswordHasher(), new SystemClock());
await services.Auth.SeedDefaultUsers();

var app = ApiServer.Build(builder, new ApiDependencies(services, db.Ping, config.TrainingMode, TimeProvider.System));
app.Logger.LogInformation("listening on :{Port}, trainingMode={TrainingMode}", config.Port, config.TrainingMode);
await app.RunAsync();
await db.DisposeAsync();
return 0;
