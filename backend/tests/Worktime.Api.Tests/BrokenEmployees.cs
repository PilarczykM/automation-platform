using Worktime.Application;
using Worktime.Domain.Employees;

namespace Worktime.Api.Tests;

public sealed class BrokenEmployees(IEmployeeRepository inner) : IEmployeeRepository
{
    public const string Secret = "pq: secret connection detail";

    public Task<Employee> Create(Employee e, CancellationToken ct = default) => inner.Create(e, ct);
    public Task Update(Employee e, CancellationToken ct = default) => inner.Update(e, ct);
    public Task<Employee?> Get(long id, CancellationToken ct = default) => inner.Get(id, ct);
    public Task<Employee?> FindByRegistryKey(string key, CancellationToken ct = default) => inner.FindByRegistryKey(key, ct);
    public Task<Employee?> FindByRcpKey(string key, CancellationToken ct = default) => inner.FindByRcpKey(key, ct);
    public Task<IReadOnlyList<Employee>> List(EmployeeFilter filter, CancellationToken ct = default) =>
        throw new InvalidOperationException(Secret);
}
