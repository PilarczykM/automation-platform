using Worktime.Domain.Employees;
using Worktime.Domain.Importing;
using Worktime.Domain.Realizations;
using Worktime.Domain.Users;

namespace Worktime.Application;


public sealed class DuplicateRegistryNumberException() : Exception("duplicate registry number");

public sealed class DuplicateRcpCardNumberException() : Exception("duplicate rcp card number");

public sealed class DuplicateRealizationException() : Exception("duplicate realization for employee and date");

public sealed class RecordNotFoundException() : Exception("not found");

public sealed record EmployeeFilter(bool? Active = null);

public interface IEmployeeRepository
{
    Task<Employee> Create(Employee e, CancellationToken ct = default);
    Task Update(Employee e, CancellationToken ct = default);
    Task<Employee?> Get(long id, CancellationToken ct = default);
    Task<Employee?> FindByRegistryKey(string key, CancellationToken ct = default);
    Task<Employee?> FindByRcpKey(string key, CancellationToken ct = default);
    Task<IReadOnlyList<Employee>> List(EmployeeFilter filter, CancellationToken ct = default);
}

public sealed record RealizationFilter(long? EmployeeId = null, DateOnly? From = null, DateOnly? To = null);

public interface IRealizationRepository
{
    Task<Realization> Create(Realization r, CancellationToken ct = default);
    Task Update(Realization r, CancellationToken ct = default);
    Task<Realization?> Get(long id, CancellationToken ct = default);
    Task<Realization?> FindByEmployeeAndDate(long employeeId, DateOnly date, CancellationToken ct = default);
    Task<IReadOnlyList<Realization>> List(RealizationFilter filter, CancellationToken ct = default);
}

public interface IImportRepository
{
    Task<Import> Save(Import imp, CancellationToken ct = default);

    Task<Import?> Get(long id, CancellationToken ct = default);

    Task<IReadOnlyList<Import>> List(CancellationToken ct = default);
}

public interface IUserRepository
{
    Task Upsert(User u, CancellationToken ct = default);
    Task<User?> FindByLogin(string login, CancellationToken ct = default);
}

public interface IPasswordHasher
{
    string Hash(string plain);
    bool Matches(string hash, string plain);
}

public interface IDataResetter
{
    Task Reset(CancellationToken ct = default);
}

public interface ITxManager
{
    Task WithinTx(Func<Task> fn, CancellationToken ct = default);
}

public interface IClock
{
    DateTimeOffset Now { get; }
}

public sealed class SystemClock : IClock
{
    public DateTimeOffset Now => DateTimeOffset.UtcNow;
}
