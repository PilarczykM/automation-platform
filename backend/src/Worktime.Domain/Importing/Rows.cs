using Worktime.Domain.Calendar;
using Worktime.Domain.Errors;

namespace Worktime.Domain.Importing;

public sealed record RealizationRow(string RegistryNumber, DateOnly Date, TimeRange Plan, string Comment);

public sealed record WorkTimeRow(string RcpCardNumber, DateOnly Date, TimeRange Actual);

public sealed class InvalidRowException(string message) : Exception(message);

public static class Rows
{
    public static RealizationRow ParseRealization(IReadOnlyList<string> v)
    {
        var want = Csv.RealizationHeader.Count;
        if (v.Count != want && v.Count != want - 1)
        {
            throw ColumnsError(want, v.Count);
        }
        if (v[0].Length == 0)
        {
            throw new InvalidRowException("Brak wartości NUMER_EWIDENCYJNY.");
        }
        var d = ParseDate(v[1]);
        var plan = ParseRange(v[2], v[3], "PLAN_OD", "PLAN_DO");
        return new RealizationRow(v[0], d, plan, v.Count == want ? v[4] : "");
    }

    public static WorkTimeRow ParseWorkTime(IReadOnlyList<string> v)
    {
        var want = Csv.WorkTimeHeader.Count;
        if (v.Count != want)
        {
            throw ColumnsError(want, v.Count);
        }
        if (v[0].Length == 0)
        {
            throw new InvalidRowException("Brak wartości NUMER_KARTY_RCP.");
        }
        var d = ParseDate(v[1]);
        var actual = ParseRange(v[2], v[3], "WEJSCIE", "WYJSCIE");
        return new WorkTimeRow(v[0], d, actual);
    }

    private static InvalidRowException ColumnsError(int want, int got) =>
        new($"Nieprawidłowa liczba kolumn: oczekiwano {want}, jest {got}.");

    private static DateOnly ParseDate(string s)
    {
        if (s.Length == 0)
        {
            throw new InvalidRowException("Brak wartości DATA.");
        }
        try
        {
            return Dates.Parse(s);
        }
        catch (AppError e)
        {
            throw new InvalidRowException($"DATA: {e.Message}");
        }
    }

    private static TimeRange ParseRange(string from, string to, string fromCol, string toCol)
    {
        var times = new TimeOfDay[2];
        (string Val, string Col)[] cols = [(from, fromCol), (to, toCol)];
        for (var i = 0; i < cols.Length; i++)
        {
            if (cols[i].Val.Length == 0)
            {
                throw new InvalidRowException($"Brak wartości {cols[i].Col}.");
            }
            try
            {
                times[i] = TimeOfDay.Parse(cols[i].Val);
            }
            catch (AppError e)
            {
                throw new InvalidRowException($"{cols[i].Col}: {e.Message}");
            }
        }
        try
        {
            return TimeRange.Create(times[0], times[1]);
        }
        catch (EndNotAfterStartException)
        {
            throw new InvalidRowException($"{toCol} musi być późniejsze niż {fromCol}.");
        }
    }
}
