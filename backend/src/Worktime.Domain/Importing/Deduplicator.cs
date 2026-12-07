using Worktime.Domain.Employees;

namespace Worktime.Domain.Importing;

public sealed class Deduplicator
{
    private readonly HashSet<string> _seen = new(StringComparer.Ordinal);

    public bool Seen(IReadOnlyList<string> values)
    {
        if (values.Count < 2)
        {
            return false;
        }
        var number = EmployeeNumber.NumberKey(values[0]);
        var date = values[1].Trim();
        if (number.Length == 0 || date.Length == 0)
        {
            return false;
        }
        return !_seen.Add(number + "\0" + date);
    }
}
