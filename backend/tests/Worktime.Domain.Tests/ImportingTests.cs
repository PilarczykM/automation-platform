using System.Text;
using Worktime.Domain.Calendar;
using Worktime.Domain.Errors;
using Worktime.Domain.Importing;

namespace Worktime.Domain.Tests;

public class CsvTests
{
    private static IReadOnlyList<RawRow> Parse(string input) => Csv.Parse(Encoding.UTF8.GetBytes(input), Csv.RealizationHeader);

    private static void ExpectFileError(Action act, string code) => Expect.Validation(act, code, "file");

    [Fact]
    public void ReadsRowsWithLineNumbersAndTrimmedValues()
    {
        var rows = Parse("NUMER_EWIDENCYJNY;DATA;PLAN_OD;PLAN_DO;KOMENTARZ\n EW-1 ; 2026-10-01;08:00 ;16:00; uwaga \nEW-2;2026-10-02;08:00;16:00;\n");
        Assert.Equal(2, rows.Count);
        Assert.Equal(2, rows[0].Line);
        Assert.Equal(["EW-1", "2026-10-01", "08:00", "16:00", "uwaga"], rows[0].Values);
        Assert.Equal(3, rows[1].Line);
        Assert.Equal(["EW-2", "2026-10-02", "08:00", "16:00", ""], rows[1].Values);
    }

    [Fact]
    public void AcceptsAndIgnoresBom() =>
        Assert.Single(Parse("﻿NUMER_EWIDENCYJNY;DATA;PLAN_OD;PLAN_DO;KOMENTARZ\nEW-1;2026-10-01;08:00;16:00;\n"));

    [Fact]
    public void HandlesCrlf()
    {
        var rows = Parse("NUMER_EWIDENCYJNY;DATA;PLAN_OD;PLAN_DO;KOMENTARZ\r\nEW-1;2026-10-01;08:00;16:00;x\r\n");
        Assert.Equal("x", rows[0].Values[4]);
        Assert.Equal("EW-1;2026-10-01;08:00;16:00;x", rows[0].Raw);
    }

    [Fact]
    public void SkipsBlankLinesButKeepsLineNumbers()
    {
        var rows = Parse("NUMER_EWIDENCYJNY;DATA;PLAN_OD;PLAN_DO;KOMENTARZ\n\nEW-1;2026-10-01;08:00;16:00;\n   \n\t\nEW-2;2026-10-02;08:00;16:00;\n\n\n");
        Assert.Equal(2, rows.Count);
        Assert.Equal(3, rows[0].Line);
        Assert.Equal(6, rows[1].Line);
    }

    [Fact]
    public void HeaderOnlyIsValidWithZeroRows() => Assert.Empty(Parse("NUMER_EWIDENCYJNY;DATA;PLAN_OD;PLAN_DO;KOMENTARZ\n"));

    [Theory]
    [InlineData("")]
    [InlineData("﻿")]
    [InlineData("\n\n")]
    [InlineData("  \n\t\n")]
    public void I2_RejectsEmptyFile(string input) => ExpectFileError(() => Parse(input), ErrorCodes.I2EmptyFile);

    [Theory]
    [InlineData("EW-1;2026-10-01;08:00;16:00;\n")]
    [InlineData("DATA;NUMER_EWIDENCYJNY;PLAN_OD;PLAN_DO;KOMENTARZ\n")]
    [InlineData("NUMER_EWIDENCYJNY;DATA;PLAN_OD;PLAN_DO\n")]
    [InlineData("NUMER_EWIDENCYJNY;DATA;PLAN_OD;PLAN_DO;KOMENTARZ;X\n")]
    [InlineData("numer_ewidencyjny;data;plan_od;plan_do;komentarz\n")]
    [InlineData("NUMER_EWIDENCYJNY;DATA;PLAN_OD;PLAN_D0;KOMENTARZ\n")]
    [InlineData("NUMER_EWIDENCYJNY,DATA,PLAN_OD,PLAN_DO,KOMENTARZ\n")]
    [InlineData("NUMER_KARTY_RCP;DATA;WEJSCIE;WYJSCIE\n")]
    public void I2_RejectsMissingOrWrongHeader(string header)
    {
        var e = Assert.Throws<AppError>(() => Parse(header + "EW-1;2026-10-01;08:00;16:00;\n"));
        Assert.Equal(ErrorCodes.I2InvalidHeader, e.Code);
        Assert.Equal("file", e.Field);
        Assert.Equal("Błędny nagłówek pliku. Oczekiwano: NUMER_EWIDENCYJNY;DATA;PLAN_OD;PLAN_DO;KOMENTARZ.", e.Message);
    }

    [Fact]
    public void HeaderCellsAreTrimmed() => Assert.Empty(Parse(" NUMER_EWIDENCYJNY ; DATA;PLAN_OD;PLAN_DO;KOMENTARZ \n"));

    [Fact]
    public void I2_RejectsNonUtf8()
    {
        var bytes = Encoding.UTF8.GetBytes("NUMER_EWIDENCYJNY;DATA;PLAN_OD;PLAN_DO;KOMENTARZ\nEW-1;2026-10-01;08:00;16:00;").Concat(new byte[] { 0xff, 0x0a }).ToArray();
        ExpectFileError(() => Csv.Parse(bytes, Csv.RealizationHeader), ErrorCodes.I2InvalidEncoding);
    }
}

public class DeduplicatorTests
{
    [Fact]
    public void I4_FirstOccurrenceWins()
    {
        var d = new Deduplicator();
        Assert.False(d.Seen(["ABC1", "2026-10-01"]));
        Assert.True(d.Seen(["ABC1", "2026-10-01"]));
        Assert.False(d.Seen(["ABC1", "2026-10-02"]));
        Assert.False(d.Seen(["ABC2", "2026-10-01"]));
    }

    [Fact]
    public void I4_P6_KeyIgnoresCaseAndWhitespace()
    {
        var d = new Deduplicator();
        Assert.False(d.Seen(["ABC1", "2026-10-01"]));
        Assert.True(d.Seen(["abc1", "2026-10-01"]));
        Assert.True(d.Seen([" Abc1 ", " 2026-10-01 "]));
    }

    [Fact]
    public void RowsWithoutKeyAreNeverDuplicates()
    {
        var d = new Deduplicator();
        string[][] rows = [["", "2026-10-01"], ["", "2026-10-01"], ["ABC1", ""], ["ABC1", ""], ["ABC1"], ["ABC1"]];
        foreach (var v in rows)
        {
            Assert.False(d.Seen(v));
        }
    }
}

public class ImportTests
{
    [Fact]
    public void I3_CountsOkErrorsAndSkipped()
    {
        var at = new DateTimeOffset(2026, 10, 1, 12, 0, 0, TimeSpan.Zero);
        string[] statuses =
        [
            RowStatus.Ok, RowStatus.InvalidData, RowStatus.DuplicateInFile, RowStatus.EmployeeNotFound,
            RowStatus.EmployeeInactive, RowStatus.RealizationExists, RowStatus.NoRealization, RowStatus.Ok,
            RowStatus.DuplicateInFile,
        ];
        var rows = statuses.Select((s, i) => new RowResult(i + 2, "", s, "")).ToList();
        var imp = Import.Create(ImportKind.Realizations, "plik.csv", "admin", at, rows);
        Assert.Equal("plik.csv", imp.FileName);
        Assert.Equal("admin", imp.UserLogin);
        Assert.Equal(at, imp.CreatedAt);
        Assert.Equal(new ImportSummary(9, 2, 5, 2), imp.Summary);
        Assert.Equal(9, imp.Rows!.Count);
    }

    [Fact]
    public void StatusesMatchSpecification()
    {
        Assert.Equal("OK", RowStatus.Ok);
        Assert.Equal("BLEDNE_DANE", RowStatus.InvalidData);
        Assert.Equal("PRACOWNIK_NIE_ISTNIEJE", RowStatus.EmployeeNotFound);
        Assert.Equal("PRACOWNIK_NIEAKTYWNY", RowStatus.EmployeeInactive);
        Assert.Equal("REALIZACJA_JUZ_ISTNIEJE", RowStatus.RealizationExists);
        Assert.Equal("BRAK_REALIZACJI", RowStatus.NoRealization);
        Assert.Equal("DUPLIKAT_W_PLIKU", RowStatus.DuplicateInFile);
    }
}

public class RowsTests
{
    [Fact]
    public void Realization_Valid()
    {
        var r = Rows.ParseRealization(["EW-1", "2026-10-01", "08:00", "16:00", "uwaga"]);
        Assert.Equal("EW-1", r.RegistryNumber);
        Assert.Equal("2026-10-01", Dates.Format(r.Date));
        Assert.Equal("16:00", r.Plan.To.ToString());
        Assert.Equal("uwaga", r.Comment);
    }

    [Fact]
    public void Realization_CommentOptionalAlsoWhenTrailingColumnMissing() =>
        Assert.Empty(Rows.ParseRealization(["EW-1", "2026-10-01", "08:00", "16:00"]).Comment);

    public static TheoryData<string[], string> InvalidRealizationRows => new()
    {
        { ["", "2026-10-01", "08:00", "16:00", ""], "Brak wartości NUMER_EWIDENCYJNY." },
        { ["EW-1", "", "08:00", "16:00", ""], "Brak wartości DATA." },
        { ["EW-1", "01.10.2026", "08:00", "16:00", ""], "DATA: Data \"01.10.2026\" ma zły format, oczekiwano RRRR-MM-DD." },
        { ["EW-1", "2026-10-01", "", "16:00", ""], "Brak wartości PLAN_OD." },
        { ["EW-1", "2026-10-01", "8:00", "16:00", ""], "PLAN_OD: Godzina \"8:00\" ma zły format, oczekiwano HH:mm (00:00–23:59)." },
        { ["EW-1", "2026-10-01", "08:00", "24:00", ""], "PLAN_DO: Godzina \"24:00\" ma zły format, oczekiwano HH:mm (00:00–23:59)." },
        { ["EW-1", "2026-10-01", "08:00", "08:00", ""], "PLAN_DO musi być późniejsze niż PLAN_OD." },
        { ["EW-1", "2026-10-01", "16:00", "08:00", ""], "PLAN_DO musi być późniejsze niż PLAN_OD." },
        { ["EW-1", "2026-10-01", "08:00"], "Nieprawidłowa liczba kolumn: oczekiwano 5, jest 3." },
        { ["EW-1", "2026-10-01", "08:00", "16:00", "", "x"], "Nieprawidłowa liczba kolumn: oczekiwano 5, jest 6." },
    };

    [Theory]
    [MemberData(nameof(InvalidRealizationRows))]
    public void Realization_InvalidData(string[] values, string message) =>
        Assert.Equal(message, Assert.Throws<InvalidRowException>(() => Rows.ParseRealization(values)).Message);

    [Fact]
    public void WorkTime_Valid()
    {
        var r = Rows.ParseWorkTime(["CARD-1", "2026-10-01", "07:58", "16:03"]);
        Assert.Equal("CARD-1", r.RcpCardNumber);
        Assert.Equal("07:58", r.Actual.From.ToString());
    }

    public static TheoryData<string[], string> InvalidWorkTimeRows => new()
    {
        { ["", "2026-10-01", "08:00", "16:00"], "Brak wartości NUMER_KARTY_RCP." },
        { ["CARD-1", "2026-02-30", "08:00", "16:00"], "DATA: Data \"2026-02-30\" ma zły format, oczekiwano RRRR-MM-DD." },
        { ["CARD-1", "2026-10-01", "", "16:00"], "Brak wartości WEJSCIE." },
        { ["CARD-1", "2026-10-01", "08:00", ""], "Brak wartości WYJSCIE." },
        { ["CARD-1", "2026-10-01", "8.00", "16:00"], "WEJSCIE: Godzina \"8.00\" ma zły format, oczekiwano HH:mm (00:00–23:59)." },
        { ["CARD-1", "2026-10-01", "08:00", "08:00"], "WYJSCIE musi być późniejsze niż WEJSCIE." },
        { ["CARD-1", "2026-10-01", "16:00", "08:00"], "WYJSCIE musi być późniejsze niż WEJSCIE." },
        { ["CARD-1", "2026-10-01", "08:00"], "Nieprawidłowa liczba kolumn: oczekiwano 4, jest 3." },
        { ["CARD-1", "2026-10-01", "08:00", "16:00", ""], "Nieprawidłowa liczba kolumn: oczekiwano 4, jest 5." },
    };

    [Theory]
    [MemberData(nameof(InvalidWorkTimeRows))]
    public void WorkTime_InvalidData(string[] values, string message) =>
        Assert.Equal(message, Assert.Throws<InvalidRowException>(() => Rows.ParseWorkTime(values)).Message);
}
