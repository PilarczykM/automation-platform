using System.Globalization;
using System.Text.RegularExpressions;
using Worktime.Domain.Errors;

namespace Worktime.Domain.Calendar;

public readonly partial record struct TimeOfDay
{
    private TimeOfDay(int minutes) => Minutes = minutes;

    public int Minutes { get; }

    [GeneratedRegex(@"^([01][0-9]|2[0-3]):([0-5][0-9])\z")]
    private static partial Regex Pattern();

    public static TimeOfDay Parse(string s)
    {
        var m = Pattern().Match(s);
        if (!m.Success)
        {
            throw AppError.Validation(ErrorCodes.R9InvalidTime, "",
                $"Godzina {Quote.Of(s)} ma zły format, oczekiwano HH:mm (00:00–23:59).");
        }
        var h = int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
        var mm = int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
        return new TimeOfDay(h * 60 + mm);
    }

    public static TimeOfDay FromMinutes(int minutes)
    {
        if (minutes is < 0 or >= 24 * 60)
        {
            throw new ArgumentOutOfRangeException(nameof(minutes), minutes, "minutes out of range");
        }
        return new TimeOfDay(minutes);
    }

    public override string ToString() =>
        string.Create(CultureInfo.InvariantCulture, $"{Minutes / 60:00}:{Minutes % 60:00}");
}

public sealed class EndNotAfterStartException() : Exception("end must be after start");

public readonly record struct TimeRange
{
    private TimeRange(TimeOfDay from, TimeOfDay to)
    {
        From = from;
        To = to;
    }

    public TimeOfDay From { get; }
    public TimeOfDay To { get; }

    public static TimeRange Create(TimeOfDay from, TimeOfDay to)
    {
        if (to.Minutes <= from.Minutes)
        {
            throw new EndNotAfterStartException();
        }
        return new TimeRange(from, to);
    }
}
