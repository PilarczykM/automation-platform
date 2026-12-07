using System.Text;
using Worktime.Domain.Employees;
using Worktime.Domain.Errors;
using Worktime.Domain.Importing;
using Worktime.Testing.Fakes;

namespace Worktime.Application.Tests;

internal sealed class TestEnv
{
    public TestEnv()
    {
        Store = new InMemoryStore();
        Clock = new FixedClock(new DateTimeOffset(2026, 10, 1, 9, 0, 0, TimeSpan.Zero));
        Employees = new EmployeeService(Store.Employees, Store);
        Realizations = new RealizationService(Store.Employees, Store.Realizations, Store);
        Imports = new ImportService(Store.Employees, Store.Realizations, Store.Imports, Store, Clock);
    }

    public InMemoryStore Store { get; }
    public FixedClock Clock { get; }
    public EmployeeService Employees { get; }
    public RealizationService Realizations { get; }
    public ImportService Imports { get; }

    public Task<Employee> AddEmployee(string reg, string card = "") =>
        Employees.Create(new CreateEmployee(reg, card, "Jan", "Nowak"));

    public async Task<Employee> AddInactiveEmployee(string reg, string card = "")
    {
        var e = await AddEmployee(reg, card);
        return await Employees.Deactivate(e.Id);
    }

    public async Task<int> CountRealizations() => (await Realizations.List(new ListRealizations())).Count;

    public static CreateRealization Single(long employeeId, string day) =>
        new() { EmployeeId = employeeId, Date = day, PlanFrom = "08:00", PlanTo = "16:00" };

    public static CreateRealization Ranged(long employeeId, string from, string to) =>
        new() { EmployeeId = employeeId, DateFrom = from, DateTo = to, PlanFrom = "08:00", PlanTo = "16:00" };

    public const string RealizationHeader = "NUMER_EWIDENCYJNY;DATA;PLAN_OD;PLAN_DO;KOMENTARZ";
    public const string WorkTimeHeader = "NUMER_KARTY_RCP;DATA;WEJSCIE;WYJSCIE";

    public static ImportFile CsvFile(string header, params string[] lines) =>
        new("plik.csv", "admin", Encoding.UTF8.GetBytes(header + "\n" + string.Join("\n", lines) + "\n"));

    public static List<string> Statuses(Import imp) => imp.Rows!.Select(r => r.Status).ToList();
}

internal static class Expect
{
    public static async Task<AppError> Error(Func<Task> act, ErrorKind kind, string code, string field)
    {
        var e = await Assert.ThrowsAsync<AppError>(act);
        Assert.Equal(code, e.Code);
        Assert.Equal(kind, e.Kind);
        Assert.Equal(field, e.Field);
        Assert.NotEmpty(e.Message);
        return e;
    }
}
