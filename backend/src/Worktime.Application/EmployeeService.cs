using Worktime.Domain.Employees;
using Worktime.Domain.Errors;

namespace Worktime.Application;

public sealed record CreateEmployee(string RegistryNumber, string RcpCardNumber, string FirstName, string LastName);

public sealed class EmployeeService(IEmployeeRepository repo, ITxManager tx)
{
    public async Task<Employee> Create(CreateEmployee cmd, CancellationToken ct = default)
    {
        var e = Employee.Create(new NewEmployeeParams(cmd.RegistryNumber, cmd.RcpCardNumber, cmd.FirstName, cmd.LastName));
        Employee? created = null;
        await tx.WithinTx(async () =>
        {
            await EnsureUnique(e, ct);
            try
            {
                created = await repo.Create(e, ct);
            }
            catch (DuplicateRegistryNumberException)
            {
                throw RegistryTaken();
            }
            catch (DuplicateRcpCardNumberException)
            {
                throw RcpCardTaken();
            }
        }, ct);
        return created!;
    }

    private async Task EnsureUnique(Employee e, CancellationToken ct)
    {
        if (await repo.FindByRegistryKey(e.RegistryNumber.Key, ct) is not null)
        {
            throw RegistryTaken();
        }
        if (e.RcpCardNumber.IsEmpty)
        {
            return;
        }
        if (await repo.FindByRcpKey(e.RcpCardNumber.Key, ct) is not null)
        {
            throw RcpCardTaken();
        }
    }

    private static AppError RegistryTaken() => AppError.Conflict(ErrorCodes.P1RegistryTaken, "registryNumber",
        "Pracownik o tym numerze ewidencyjnym już istnieje.");

    private static AppError RcpCardTaken() => AppError.Conflict(ErrorCodes.P2RcpCardTaken, "rcpCardNumber",
        "Pracownik o tym numerze karty RCP już istnieje.");

    public async Task<Employee> Get(long id, CancellationToken ct = default) =>
        await repo.Get(id, ct) ?? throw EmployeeNotFound();

    internal static AppError EmployeeNotFound() =>
        AppError.NotFound(ErrorCodes.NotFound, "", "Pracownik nie istnieje.");

    public Task<Employee> Activate(long id, CancellationToken ct = default) => SetActive(id, true, ct);

    public Task<Employee> Deactivate(long id, CancellationToken ct = default) => SetActive(id, false, ct);

    private async Task<Employee> SetActive(long id, bool active, CancellationToken ct)
    {
        Employee? result = null;
        await tx.WithinTx(async () =>
        {
            var e = await Get(id, ct);
            if (active)
            {
                e.Activate();
            }
            else
            {
                e.Deactivate();
            }
            result = e;
            await repo.Update(e, ct);
        }, ct);
        return result!;
    }

    public Task<IReadOnlyList<Employee>> List(bool? active, CancellationToken ct = default) =>
        repo.List(new EmployeeFilter(active), ct);
}
