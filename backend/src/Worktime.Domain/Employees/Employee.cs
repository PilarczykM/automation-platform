using Worktime.Domain.Errors;

namespace Worktime.Domain.Employees;

public readonly record struct EmployeeNumber
{
    public EmployeeNumber(string? value) => Value = (value ?? "").Trim();

    public string Value { get; }
    public string Key => NumberKey(Value);
    public bool IsEmpty => Value.Length == 0;

    public static string NumberKey(string s) => s.Trim().ToLowerInvariant();

    public override string ToString() => Value;
}

public sealed record NewEmployeeParams(string RegistryNumber, string RcpCardNumber, string FirstName, string LastName);

public sealed record EmployeeSnapshot(long Id, string RegistryNumber, string RcpCardNumber, string FirstName, string LastName, bool Active);

public sealed class Employee
{
    private Employee(long id, EmployeeNumber registryNumber, EmployeeNumber rcpCardNumber, string firstName, string lastName, bool active)
    {
        Id = id;
        RegistryNumber = registryNumber;
        RcpCardNumber = rcpCardNumber;
        FirstName = firstName;
        LastName = lastName;
        Active = active;
    }

    public long Id { get; }
    public EmployeeNumber RegistryNumber { get; }
    public EmployeeNumber RcpCardNumber { get; }
    public string FirstName { get; }
    public string LastName { get; }
    public bool Active { get; private set; }

    public static Employee Create(NewEmployeeParams p)
    {
        var reg = new EmployeeNumber(p.RegistryNumber);
        if (reg.IsEmpty)
        {
            throw AppError.Validation(ErrorCodes.Required, "registryNumber", "Numer ewidencyjny jest wymagany.");
        }
        var first = (p.FirstName ?? "").Trim();
        var last = (p.LastName ?? "").Trim();
        if (first.Length == 0)
        {
            throw AppError.Validation(ErrorCodes.P3FirstNameEmpty, "firstName", "Imię nie może być puste.");
        }
        if (last.Length == 0)
        {
            throw AppError.Validation(ErrorCodes.P3LastNameEmpty, "lastName", "Nazwisko nie może być puste.");
        }
        return new Employee(0, reg, new EmployeeNumber(p.RcpCardNumber), first, last, true);
    }

    public static Employee Restore(EmployeeSnapshot s) =>
        new(s.Id, new EmployeeNumber(s.RegistryNumber), new EmployeeNumber(s.RcpCardNumber), s.FirstName, s.LastName, s.Active);

    public EmployeeSnapshot Snapshot() =>
        new(Id, RegistryNumber.Value, RcpCardNumber.Value, FirstName, LastName, Active);

    public Employee WithId(long id) => new(id, RegistryNumber, RcpCardNumber, FirstName, LastName, Active);

    public void Activate() => Active = true;

    public void Deactivate() => Active = false;
}
