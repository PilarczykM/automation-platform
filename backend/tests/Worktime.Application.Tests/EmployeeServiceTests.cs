using Worktime.Domain.Employees;
using Worktime.Domain.Errors;
using Worktime.Testing.Fakes;

namespace Worktime.Application.Tests;

public class EmployeeServiceTests
{
    [Fact]
    public async Task Create_Succeeds()
    {
        var emp = await new TestEnv().AddEmployee("EW-1", "RCP-1");
        Assert.NotEqual(0, emp.Id);
        Assert.True(emp.Active);
    }

    [Fact]
    public async Task Create_P3_ValidationErrorAndNothingSaved()
    {
        var env = new TestEnv();
        await Expect.Error(() => env.Employees.Create(new CreateEmployee("EW-1", "", " ", "X")),
            ErrorKind.Validation, ErrorCodes.P3FirstNameEmpty, "firstName");
        Assert.Empty(await env.Employees.List(null));
    }

    [Theory]
    [InlineData("ABC1")]
    [InlineData("abc1")]
    [InlineData("ABC1 ")]
    [InlineData(" aBc1")]
    public async Task Create_P1_P6_DuplicateRegistryNumberIsConflict(string duplicate)
    {
        var env = new TestEnv();
        await env.AddEmployee("ABC1");
        await Expect.Error(() => env.Employees.Create(new CreateEmployee(duplicate, "", "A", "B")),
            ErrorKind.Conflict, ErrorCodes.P1RegistryTaken, "registryNumber");
    }

    [Fact]
    public async Task Create_P2_P6_DuplicateRcpCardIsConflict()
    {
        var env = new TestEnv();
        await env.AddEmployee("EW-1", "CARD-1");
        await Expect.Error(() => env.Employees.Create(new CreateEmployee("EW-2", " card-1", "A", "B")),
            ErrorKind.Conflict, ErrorCodes.P2RcpCardTaken, "rcpCardNumber");
    }

    [Fact]
    public async Task Create_ValidationBeforeConflict()
    {
        var env = new TestEnv();
        await env.AddEmployee("EW-1");
        await Expect.Error(() => env.Employees.Create(new CreateEmployee("EW-1", "", "", "B")),
            ErrorKind.Validation, ErrorCodes.P3FirstNameEmpty, "firstName");
    }

    private sealed class RacingEmployees(IEmployeeRepository inner, Exception error) : IEmployeeRepository
    {
        public Task<Employee> Create(Employee e, CancellationToken ct = default) => Task.FromException<Employee>(error);
        public Task Update(Employee e, CancellationToken ct = default) => inner.Update(e, ct);
        public Task<Employee?> Get(long id, CancellationToken ct = default) => inner.Get(id, ct);
        public Task<Employee?> FindByRegistryKey(string key, CancellationToken ct = default) => inner.FindByRegistryKey(key, ct);
        public Task<Employee?> FindByRcpKey(string key, CancellationToken ct = default) => inner.FindByRcpKey(key, ct);
        public Task<IReadOnlyList<Employee>> List(EmployeeFilter filter, CancellationToken ct = default) => inner.List(filter, ct);
    }

    public static TheoryData<Exception, string, string> RaceErrors => new()
    {
        { new DuplicateRegistryNumberException(), ErrorCodes.P1RegistryTaken, "registryNumber" },
        { new DuplicateRcpCardNumberException(), ErrorCodes.P2RcpCardTaken, "rcpCardNumber" },
    };

    [Theory]
    [MemberData(nameof(RaceErrors))]
    public async Task Create_RepositoryUniqueViolationIsMappedToConflict(Exception error, string code, string field)
    {
        var store = new InMemoryStore();
        var service = new EmployeeService(new RacingEmployees(store.Employees, error), store);
        await Expect.Error(() => service.Create(new CreateEmployee("EW-1", "C", "A", "B")), ErrorKind.Conflict, code, field);
    }

    [Fact]
    public async Task Get_NotFound() =>
        await Expect.Error(() => new TestEnv().Employees.Get(12345), ErrorKind.NotFound, ErrorCodes.NotFound, "");

    [Fact]
    public async Task Deactivate_P4_KeepsDataAndActivate_P5_Restores()
    {
        var env = new TestEnv();
        var emp = await env.AddEmployee("EW-1", "RCP-1");

        var off = await env.Employees.Deactivate(emp.Id);
        Assert.False(off.Active);
        Assert.Equal(emp.Snapshot() with { Active = false }, (await env.Employees.Get(emp.Id)).Snapshot());

        var on = await env.Employees.Activate(emp.Id);
        Assert.Equal(emp.Snapshot(), on.Snapshot());
    }

    [Fact]
    public async Task DeactivateAndActivate_AreIdempotent()
    {
        var env = new TestEnv();
        var emp = await env.AddEmployee("EW-1");
        await env.Employees.Activate(emp.Id);
        await env.Employees.Deactivate(emp.Id);
        await env.Employees.Deactivate(emp.Id);
    }

    [Fact]
    public async Task ActivateAndDeactivate_NotFound()
    {
        var env = new TestEnv();
        await Expect.Error(() => env.Employees.Activate(999), ErrorKind.NotFound, ErrorCodes.NotFound, "");
        await Expect.Error(() => env.Employees.Deactivate(999), ErrorKind.NotFound, ErrorCodes.NotFound, "");
    }

    [Fact]
    public async Task List_FiltersByActive()
    {
        var env = new TestEnv();
        await env.AddEmployee("EW-1");
        await env.AddInactiveEmployee("EW-2");

        Assert.Equal(2, (await env.Employees.List(null)).Count);
        Assert.Equal("EW-1", Assert.Single(await env.Employees.List(true)).RegistryNumber.Value);
        Assert.Equal("EW-2", Assert.Single(await env.Employees.List(false)).RegistryNumber.Value);
    }
}
