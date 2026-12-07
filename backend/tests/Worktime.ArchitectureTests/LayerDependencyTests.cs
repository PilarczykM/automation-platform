using System.Reflection;

namespace Worktime.ArchitectureTests;

public class LayerDependencyTests
{
    private static readonly Assembly Domain = typeof(Worktime.Domain.Errors.AppError).Assembly;
    private static readonly Assembly Application = typeof(Worktime.Application.EmployeeService).Assembly;
    private static readonly Assembly Infrastructure = typeof(Worktime.Infrastructure.Postgres.PostgresDatabase).Assembly;
    private static readonly Assembly Api = typeof(Worktime.Api.Http.ApiRoutes).Assembly;

    private static IReadOnlyList<string> References(Assembly assembly) =>
        assembly.GetReferencedAssemblies().Select(a => a.Name!).ToList();

    private static void AssertReferencesOnly(Assembly assembly, params string[] allowedWorktime)
    {
        var worktime = References(assembly).Where(n => n.StartsWith("Worktime.", StringComparison.Ordinal)).Order();
        Assert.Equal(allowedWorktime.Order(), worktime);
    }

    private static void AssertNoReferenceStartingWith(Assembly assembly, params string[] forbidden)
    {
        var offending = References(assembly).Where(n => forbidden.Any(f => n.StartsWith(f, StringComparison.Ordinal))).ToList();
        Assert.True(offending.Count == 0, $"{assembly.GetName().Name} nie może zależeć od: {string.Join(", ", offending)}");
    }

    [Fact]
    public void Domain_DependsOnNothingFromWorktime() => AssertReferencesOnly(Domain);

    [Fact]
    public void Application_DependsOnlyOnDomain() => AssertReferencesOnly(Application, "Worktime.Domain");

    [Fact]
    public void Infrastructure_DependsOnApplicationAndDomain() =>
        AssertReferencesOnly(Infrastructure, "Worktime.Application", "Worktime.Domain");

    [Fact]
    public void Api_DoesNotDependOnTestCode() =>
        AssertNoReferenceStartingWith(Api, "Worktime.Testing", "xunit");

    [Fact]
    public void DomainAndApplication_DoNotDependOnFrameworks()
    {
        string[] frameworks = ["Npgsql", "Dapper", "BCrypt", "Microsoft.AspNetCore", "Microsoft.Extensions"];
        AssertNoReferenceStartingWith(Domain, frameworks);
        AssertNoReferenceStartingWith(Application, frameworks);
    }

    [Fact]
    public void Infrastructure_DoesNotDependOnHttp() =>
        AssertNoReferenceStartingWith(Infrastructure, "Microsoft.AspNetCore", "Worktime.Api");
}
