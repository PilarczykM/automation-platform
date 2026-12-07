using Worktime.Domain.Calendar;
using Worktime.Domain.Errors;

namespace Worktime.Domain.Tests;

public class DateTests
{
    [Fact]
    public void ParseDate_AcceptsIsoDate() => Assert.Equal("2026-10-01", Dates.Format(Dates.Parse("2026-10-01")));

    [Theory]
    [InlineData("")]
    [InlineData("2026-1-01")]
    [InlineData("01-10-2026")]
    [InlineData("2026/10/01")]
    [InlineData("2026-02-30")]
    [InlineData("2026-13-01")]
    [InlineData("2026-10-01T00:00")]
    [InlineData(" 2026-10-01")]
    [InlineData("2026-10-01\n")]
    [InlineData("２０２６-10-01")]
    public void ParseDate_RejectsInvalid(string input) =>
        Expect.Validation(() => Dates.Parse(input), ErrorCodes.InvalidDate, "");

    [Fact]
    public void ParseDate_MessageQuotesInput() =>
        Assert.Equal("Data \"2026-13-01\" ma zły format, oczekiwano RRRR-MM-DD.",
            Assert.Throws<AppError>(() => Dates.Parse("2026-13-01")).Message);

    [Fact]
    public void Date_AddDaysCrossesYear()
    {
        var d = Dates.Parse("2026-12-31");
        var next = d.AddDays(1);
        Assert.Equal("2027-01-01", Dates.Format(next));
        Assert.True(d < next);
    }

    [Fact]
    public void DateRange_SingleDayIsValid() =>
        Assert.Single(DateRange.Create(Dates.Parse("2026-10-01"), Dates.Parse("2026-10-01")).Days());

    [Fact]
    public void DateRange_R6_ToBeforeFromIsRejected() =>
        Expect.Validation(() => DateRange.Create(Dates.Parse("2026-10-02"), Dates.Parse("2026-10-01")),
            ErrorCodes.R6DateRangeReversed, "dateTo");

    [Fact]
    public void DateRange_R8_MaxThirtyOneDaysInclusive()
    {
        var from = Dates.Parse("2026-01-01");
        var days = DateRange.Create(from, Dates.Parse("2026-01-31")).Days();
        Assert.Equal(31, days.Count);
        Assert.Equal("2026-01-01", Dates.Format(days[0]));
        Assert.Equal("2026-01-31", Dates.Format(days[30]));

        var e = Expect.Validation(() => DateRange.Create(from, Dates.Parse("2026-02-01")),
            ErrorCodes.R8DateRangeTooLong, "dateTo");
        Assert.Equal("Zakres dat może obejmować najwyżej 31 dni (podano 32).", e.Message);
    }
}

public class TimeOfDayTests
{
    [Theory]
    [InlineData("00:00")]
    [InlineData("08:00")]
    [InlineData("12:30")]
    [InlineData("23:59")]
    public void Parse_R9_AcceptsValidTimes(string input) => Assert.Equal(input, TimeOfDay.Parse(input).ToString());

    [Theory]
    [InlineData("8:00")]
    [InlineData("08:0")]
    [InlineData("24:00")]
    [InlineData("8.00")]
    [InlineData("")]
    [InlineData("12:60")]
    [InlineData("08:00:00")]
    [InlineData(" 08:00")]
    [InlineData("ab:cd")]
    [InlineData("0800")]
    [InlineData("-1:00")]
    [InlineData("08:00\n")]
    [InlineData("٠٨:٠٠")]
    public void Parse_R9_RejectsInvalidFormats(string input) =>
        Expect.Validation(() => TimeOfDay.Parse(input), ErrorCodes.R9InvalidTime, "");

    [Fact]
    public void Parse_R9_Message() =>
        Assert.Equal("Godzina \"8:00\" ma zły format, oczekiwano HH:mm (00:00–23:59).",
            Assert.Throws<AppError>(() => TimeOfDay.Parse("8:00")).Message);

    [Theory]
    [InlineData("08:00", "16:00", true)]
    [InlineData("00:00", "00:01", true)]
    [InlineData("08:00", "08:00", false)]
    [InlineData("16:00", "08:00", false)]
    public void TimeRange_R4_EndMustBeAfterStart(string from, string to, bool ok)
    {
        if (ok)
        {
            var r = TimeRange.Create(TimeOfDay.Parse(from), TimeOfDay.Parse(to));
            Assert.Equal(from, r.From.ToString());
            Assert.Equal(to, r.To.ToString());
            return;
        }
        Assert.Throws<EndNotAfterStartException>(() => TimeRange.Create(TimeOfDay.Parse(from), TimeOfDay.Parse(to)));
    }
}

public class AppErrorTests
{
    [Fact]
    public void CarriesKindCodeFieldAndMessage()
    {
        var e = AppError.Validation(ErrorCodes.R9InvalidTime, "planFrom", "Zły format godziny.");
        Assert.Equal(ErrorKind.Validation, e.Kind);
        Assert.Equal("R9_ZLY_FORMAT_GODZINY", e.Code);
        Assert.Equal("planFrom", e.Field);
        Assert.Equal("Zły format godziny.", e.Message);
    }

    [Fact]
    public void InFieldDoesNotMutateOriginal()
    {
        var original = AppError.Validation(ErrorCodes.R9InvalidTime, "", "x");
        var moved = original.InField("planTo");
        Assert.Equal("planTo", moved.Field);
        Assert.Empty(original.Field);
    }
}
