using Worktime.Application;
using Worktime.Domain.Employees;
using Worktime.Domain.Importing;
using Worktime.Domain.Realizations;
using Worktime.Domain.Users;

namespace Worktime.Testing.Fakes;

public sealed class InMemoryStore : ITxManager, IDataResetter
{
    private readonly Lock _lock = new();
    private readonly AsyncLocal<bool> _inTx = new();
    private State _state = new();

    private sealed class State
    {
        public long NextId;
        public Dictionary<long, EmployeeSnapshot> Employees = [];
        public Dictionary<long, RealizationSnapshot> Realizations = [];
        public Dictionary<long, Import> Imports = [];
        public Dictionary<string, User> Users = new(StringComparer.Ordinal);

        public State Clone() => new()
        {
            NextId = NextId,
            Employees = new(Employees),
            Realizations = new(Realizations),
            Imports = new(Imports),
            Users = new(Users, StringComparer.Ordinal),
        };
    }

    public InMemoryStore()
    {
        Employees = new EmployeeRepo(this);
        Realizations = new RealizationRepo(this);
        Imports = new ImportRepo(this);
        Users = new UserRepo(this);
    }

    public IEmployeeRepository Employees { get; }
    public IRealizationRepository Realizations { get; }
    public IImportRepository Imports { get; }
    public IUserRepository Users { get; }

    public async Task WithinTx(Func<Task> fn, CancellationToken ct = default)
    {
        if (_inTx.Value)
        {
            await fn();
            return;
        }
        State snapshot;
        lock (_lock)
        {
            snapshot = _state.Clone();
        }
        _inTx.Value = true;
        try
        {
            await fn();
        }
        catch
        {
            lock (_lock)
            {
                _state = snapshot;
            }
            throw;
        }
        finally
        {
            _inTx.Value = false;
        }
    }

    public Task Reset(CancellationToken ct = default)
    {
        lock (_lock)
        {
            _state = new State { NextId = _state.NextId, Users = _state.Users };
        }
        return Task.CompletedTask;
    }

    private T Locked<T>(Func<State, T> fn)
    {
        lock (_lock)
        {
            return fn(_state);
        }
    }

    private sealed class EmployeeRepo(InMemoryStore s) : IEmployeeRepository
    {
        public Task<Employee> Create(Employee e, CancellationToken ct = default) => Task.FromResult(s.Locked(st =>
        {
            foreach (var row in st.Employees.Values)
            {
                if (EmployeeNumber.NumberKey(row.RegistryNumber) == e.RegistryNumber.Key)
                {
                    throw new DuplicateRegistryNumberException();
                }
                if (!e.RcpCardNumber.IsEmpty && EmployeeNumber.NumberKey(row.RcpCardNumber) == e.RcpCardNumber.Key)
                {
                    throw new DuplicateRcpCardNumberException();
                }
            }
            var created = e.WithId(++st.NextId);
            st.Employees[created.Id] = created.Snapshot();
            return created;
        }));

        public Task Update(Employee e, CancellationToken ct = default) => Task.FromResult(s.Locked(st =>
        {
            if (!st.Employees.ContainsKey(e.Id))
            {
                throw new RecordNotFoundException();
            }
            st.Employees[e.Id] = e.Snapshot();
            return true;
        }));

        public Task<Employee?> Get(long id, CancellationToken ct = default) => Task.FromResult(s.Locked(st =>
            st.Employees.TryGetValue(id, out var row) ? Employee.Restore(row) : null));

        public Task<Employee?> FindByRegistryKey(string key, CancellationToken ct = default) =>
            Find(row => EmployeeNumber.NumberKey(row.RegistryNumber) == key);

        public Task<Employee?> FindByRcpKey(string key, CancellationToken ct = default) =>
            Find(row => row.RcpCardNumber.Length > 0 && EmployeeNumber.NumberKey(row.RcpCardNumber) == key);

        private Task<Employee?> Find(Func<EmployeeSnapshot, bool> match) => Task.FromResult(s.Locked(st =>
            st.Employees.Values.Where(match).Select(Employee.Restore).FirstOrDefault()));

        public Task<IReadOnlyList<Employee>> List(EmployeeFilter filter, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<Employee>>(s.Locked(st => st.Employees.Values
                .Where(row => filter.Active is null || row.Active == filter.Active)
                .OrderBy(row => row.Id)
                .Select(Employee.Restore)
                .ToList()));
    }

    private sealed class RealizationRepo(InMemoryStore s) : IRealizationRepository
    {
        public Task<Realization> Create(Realization r, CancellationToken ct = default) => Task.FromResult(s.Locked(st =>
        {
            if (st.Realizations.Values.Any(row => row.EmployeeId == r.EmployeeId && row.Date == r.Date))
            {
                throw new DuplicateRealizationException();
            }
            var created = r.WithId(++st.NextId);
            st.Realizations[created.Id] = created.Snapshot();
            return created;
        }));

        public Task Update(Realization r, CancellationToken ct = default) => Task.FromResult(s.Locked(st =>
        {
            if (!st.Realizations.ContainsKey(r.Id))
            {
                throw new RecordNotFoundException();
            }
            st.Realizations[r.Id] = r.Snapshot();
            return true;
        }));

        public Task<Realization?> Get(long id, CancellationToken ct = default) => Task.FromResult(s.Locked(st =>
            st.Realizations.TryGetValue(id, out var row) ? Realization.Restore(row) : null));

        public Task<Realization?> FindByEmployeeAndDate(long employeeId, DateOnly date, CancellationToken ct = default) =>
            Task.FromResult(s.Locked(st => st.Realizations.Values
                .Where(row => row.EmployeeId == employeeId && row.Date == date)
                .Select(Realization.Restore)
                .FirstOrDefault()));

        public Task<IReadOnlyList<Realization>> List(RealizationFilter f, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<Realization>>(s.Locked(st => st.Realizations.Values
                .Where(row => (f.EmployeeId is null || row.EmployeeId == f.EmployeeId)
                    && (f.From is null || row.Date >= f.From)
                    && (f.To is null || row.Date <= f.To))
                .OrderBy(row => row.Date).ThenBy(row => row.Id)
                .Select(Realization.Restore)
                .ToList()));
    }

    private sealed class ImportRepo(InMemoryStore s) : IImportRepository
    {
        public Task<Import> Save(Import imp, CancellationToken ct = default) => Task.FromResult(s.Locked(st =>
        {
            var saved = imp with { Id = ++st.NextId, Rows = (imp.Rows ?? []).OrderBy(r => r.Line).ToList() };
            st.Imports[saved.Id] = saved;
            return saved;
        }));

        public Task<Import?> Get(long id, CancellationToken ct = default) => Task.FromResult(s.Locked(st =>
            st.Imports.TryGetValue(id, out var imp) ? imp with { Rows = imp.Rows!.ToList() } : null));

        public Task<IReadOnlyList<Import>> List(CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<Import>>(s.Locked(st => st.Imports.Values
                .OrderByDescending(i => i.Id)
                .Select(i => i with { Rows = null })
                .ToList()));
    }

    private sealed class UserRepo(InMemoryStore s) : IUserRepository
    {
        public Task Upsert(User u, CancellationToken ct = default) => Task.FromResult(s.Locked(st =>
        {
            var id = st.Users.TryGetValue(u.Login, out var existing) ? existing.Id : ++st.NextId;
            st.Users[u.Login] = u with { Id = id };
            return true;
        }));

        public Task<User?> FindByLogin(string login, CancellationToken ct = default) =>
            Task.FromResult(s.Locked(st => st.Users.GetValueOrDefault(login)));
    }
}
