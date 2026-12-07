using System.Globalization;
using System.Text.RegularExpressions;
using Worktime.Domain.Errors;

namespace Worktime.Domain.Calendar;

public static partial class Dates
{
    public const int MaxRangeDays = 31;

    [GeneratedRegex(@"^[0-9]{4}-[0-9]{2}-[0-9]{2}\z")]
    private static partial Regex DatePattern();

    public static DateOnly Parse(string s)
    {
        if (DatePattern().IsMatch(s) &&
            DateOnly.TryParseExact(s, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d))
        {
            return d;
        }
        throw AppError.Validation(ErrorCodes.InvalidDate, "",
            $"Data {Quote.Of(s)} ma zły format, oczekiwano RRRR-MM-DD.");
    }

    public static string Format(DateOnly d) => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
}

public readonly record struct DateRange
{
    private DateRange(DateOnly from, DateOnly to)
    {
        From = from;
        To = to;
    }

    public DateOnly From { get; }
    public DateOnly To { get; }

    public static DateRange Create(DateOnly from, DateOnly to)
    {
        if (to < from)
        {
            throw AppError.Validation(ErrorCodes.R6DateRangeReversed, "dateTo",
                "Data „do” nie może być wcześniejsza niż data „od”.");
        }
        var days = to.DayNumber - from.DayNumber + 1;
        if (days > Dates.MaxRangeDays)
        {
            throw AppError.Validation(ErrorCodes.R8DateRangeTooLong, "dateTo",
                $"Zakres dat może obejmować najwyżej {Dates.MaxRangeDays} dni (podano {days}).");
        }
        return new DateRange(from, to);
    }

    public IReadOnlyList<DateOnly> Days()
    {
        var list = new List<DateOnly>();
        for (var d = From; d <= To; d = d.AddDays(1))
        {
            list.Add(d);
        }
        return list;
    }
}
