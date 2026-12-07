using System.Text;
using Worktime.Domain.Errors;
using Worktime.Domain.Importing;
using Worktime.Domain.Realizations;
using static Worktime.Application.Tests.TestEnv;

namespace Worktime.Application.Tests;

public class ImportServiceTests
{
    [Fact]
    public async Task Realizations_I1_SavesValidRowsAndSkipsInvalid()
    {
        var env = new TestEnv();
        var emp = await env.AddEmployee("EW-1");
        var imp = await env.Imports.ImportRealizations(CsvFile(RealizationHeader,
            "EW-1;2026-10-01;08:00;16:00;pierwszy",
            "EW-1;2026-10-02;8:00;16:00;",
            "EW-1;2026-10-03;09:00;17:00"));

        Assert.Equal([RowStatus.Ok, RowStatus.InvalidData, RowStatus.Ok], Statuses(imp));
        var items = await env.Realizations.List(new ListRealizations(emp.Id));
        Assert.Equal(2, items.Count);
        Assert.Equal("pierwszy", items[0].Realization.Comment);
        Assert.Equal("09:00", items[1].Realization.Plan.From.ToString());
        Assert.Null(items[0].Realization.Actual);
    }

    [Fact]
    public async Task Realizations_IR1_FindsEmployeeByRegistryNumberP6()
    {
        var env = new TestEnv();
        await env.AddEmployee("ABC1");
        var imp = await env.Imports.ImportRealizations(CsvFile(RealizationHeader, " abc1 ;2026-10-01;08:00;16:00;"));
        Assert.Equal([RowStatus.Ok], Statuses(imp));
    }

    [Fact]
    public async Task Realizations_IR2_StatusesPerRule()
    {
        var env = new TestEnv();
        var active = await env.AddEmployee("EW-1");
        await env.AddInactiveEmployee("EW-OFF");
        await env.Realizations.Create(Single(active.Id, "2026-10-05"));

        var imp = await env.Imports.ImportRealizations(CsvFile(RealizationHeader,
            "EW-404;2026-10-01;08:00;16:00;",
            "EW-OFF;2026-10-01;08:00;16:00;",
            "EW-1;2026-10-05;08:00;16:00;",
            "EW-1;2026-10-06;16:00;08:00;",
            "EW-1;2026-10-07;08:00;24:00;",
            "EW-1;2026-10-08;08:00;16:00;ok",
            "eW-1 ;2026-10-08;10:00;12:00;"));

        Assert.Equal(
            [
                RowStatus.EmployeeNotFound, RowStatus.EmployeeInactive, RowStatus.RealizationExists,
                RowStatus.InvalidData, RowStatus.InvalidData, RowStatus.Ok, RowStatus.DuplicateInFile,
            ],
            Statuses(imp));
        Assert.All(imp.Rows!, r => Assert.NotEmpty(r.Message));
        Assert.Equal(2, await env.CountRealizations());
    }

    [Theory]
    [InlineData(RowStatus.DuplicateInFile, "EW-1;2026-10-01;08:00;16:00;", "EW-1;2026-10-01;xx;16:00;")]
    [InlineData(RowStatus.DuplicateInFile, "EW-1;2026-10-01;xx;16:00;", "EW-1;2026-10-01;08:00;16:00;")]
    [InlineData(RowStatus.InvalidData, "EW-404;2026-10-01;08:00;08:00;")]
    [InlineData(RowStatus.InvalidData, "EW-OFF;2026-10-01;8:00;16:00;")]
    [InlineData(RowStatus.EmployeeInactive, "EW-OFF;2026-10-05;08:00;16:00;")]
    public async Task Realizations_StatusPrecedence(string expected, params string[] lines)
    {
        var env = new TestEnv();
        await env.AddEmployee("EW-1");
        var off = await env.AddEmployee("EW-OFF");
        await env.Realizations.Create(Single(off.Id, "2026-10-05"));
        await env.Employees.Deactivate(off.Id);

        var imp = await env.Imports.ImportRealizations(CsvFile(RealizationHeader, lines));
        Assert.Equal(expected, imp.Rows![^1].Status);
    }

    [Theory]
    [InlineData("")]
    [InlineData("EW-1;2026-10-01;08:00;16:00;\n")]
    [InlineData(WorkTimeHeader + "\nEW-1;2026-10-01;08:00;16:00\n")]
    public async Task Realizations_I2_InvalidFileIsRejectedAndNothingRecorded(string content)
    {
        var env = new TestEnv();
        await env.AddEmployee("EW-1");
        var e = await Assert.ThrowsAsync<AppError>(() =>
            env.Imports.ImportRealizations(new ImportFile("x.csv", "admin", Encoding.UTF8.GetBytes(content))));
        Assert.Equal(ErrorKind.Validation, e.Kind);
        Assert.Empty(await env.Imports.List());
        Assert.Equal(0, await env.CountRealizations());
    }

    [Fact]
    public async Task I3_RecordsHistoryWithRowStatuses()
    {
        var env = new TestEnv();
        await env.AddEmployee("EW-1");
        var file = CsvFile(RealizationHeader,
            "EW-1;2026-10-01;08:00;16:00;", "", "EW-1;2026-10-01;08:00;16:00;", "EW-2;2026-10-01;08:00;16:00;") with
        {
            FileName = "grafik.csv",
        };

        var imp = await env.Imports.ImportRealizations(file);
        var got = await env.Imports.Get(imp.Id);
        Assert.Equal("grafik.csv", got.FileName);
        Assert.Equal("admin", got.UserLogin);
        Assert.Equal(env.Clock.Now, got.CreatedAt);
        Assert.Equal(ImportKind.Realizations, got.Kind);
        Assert.Equal(new ImportSummary(3, 1, 1, 1), got.Summary);
        Assert.Equal([2, 4, 5], got.Rows!.Select(r => r.Line));
        Assert.Single(await env.Imports.List());
    }

    [Fact]
    public async Task Get_UnknownIsNotFound() =>
        await Expect.Error(() => new TestEnv().Imports.Get(999), ErrorKind.NotFound, ErrorCodes.NotFound, "");

    [Fact]
    public async Task HeaderOnlyFileIsRecordedWithZeroRows()
    {
        var imp = await new TestEnv().Imports.ImportWorkTime(CsvFile(WorkTimeHeader));
        Assert.Equal(0, imp.Summary.Total);
        Assert.NotEqual(0, imp.Id);
    }

    [Fact]
    public async Task WorkTime_FillsActualOfExistingRealization()
    {
        var env = new TestEnv();
        var emp = await env.AddEmployee("EW-1", "CARD-1");
        var created = await env.Realizations.Create(Single(emp.Id, "2026-10-01"));

        var imp = await env.Imports.ImportWorkTime(CsvFile(WorkTimeHeader, "card-1 ;2026-10-01;07:55;16:05"));

        Assert.Equal([RowStatus.Ok], Statuses(imp));
        var got = await env.Realizations.Get(created[0].Id);
        Assert.Equal("07:55", got.Actual!.Value.From.ToString());
        Assert.Equal("16:05", got.Actual!.Value.To.ToString());
        Assert.Equal("08:00", got.Plan.From.ToString());
    }

    [Fact]
    public async Task WorkTime_IC5_OverwritesExistingActual()
    {
        var env = new TestEnv();
        var emp = await env.AddEmployee("EW-1", "CARD-1");
        var created = await env.Realizations.Create(Single(emp.Id, "2026-10-01"));
        await env.Realizations.Edit(created[0].Id, new EditInput { ActualFrom = EditField.Set("08:00"), ActualTo = EditField.Set("16:00") });

        await env.Imports.ImportWorkTime(CsvFile(WorkTimeHeader, "CARD-1;2026-10-01;09:00;15:00"));

        Assert.Equal("09:00", (await env.Realizations.Get(created[0].Id)).Actual!.Value.From.ToString());
    }

    [Fact]
    public async Task WorkTime_StatusesPerRule()
    {
        var env = new TestEnv();
        var emp = await env.AddEmployee("EW-1", "CARD-1");
        var off = await env.AddEmployee("EW-2", "CARD-OFF");
        await env.AddEmployee("EW-3");
        await env.Realizations.Create(Single(emp.Id, "2026-10-01"));
        await env.Realizations.Create(Single(off.Id, "2026-10-01"));
        await env.Employees.Deactivate(off.Id);

        var imp = await env.Imports.ImportWorkTime(CsvFile(WorkTimeHeader,
            "CARD-404;2026-10-01;08:00;16:00",
            "CARD-OFF;2026-10-01;08:00;16:00",
            "CARD-1;2026-10-02;08:00;16:00",
            "CARD-1;2026-10-03;16:00;16:00",
            "CARD-1;2026-10-01;08:00;16:00",
            "CARD-1;2026-10-01;09:00;17:00",
            "EW-3;2026-10-01;08:00;16:00"));

        Assert.Equal(
            [
                RowStatus.EmployeeNotFound, RowStatus.EmployeeInactive, RowStatus.NoRealization, RowStatus.InvalidData,
                RowStatus.Ok, RowStatus.DuplicateInFile, RowStatus.EmployeeNotFound,
            ],
            Statuses(imp));

        var items = await env.Realizations.List(new ListRealizations());
        Assert.Equal(2, items.Count);
        Assert.Null(items.Single(i => i.Employee.Id == off.Id).Realization.Actual);
    }

    [Theory]
    [InlineData("CARD-404;2026-10-09;08:00;07:00", RowStatus.InvalidData)]
    [InlineData("CARD-OFF;2026-10-09;08:00;16:00", RowStatus.EmployeeInactive)]
    [InlineData("CARD-404;2026-10-09;08:00;16:00", RowStatus.EmployeeNotFound)]
    public async Task WorkTime_StatusPrecedence(string line, string expected)
    {
        var env = new TestEnv();
        await env.AddInactiveEmployee("EW-OFF", "CARD-OFF");
        var imp = await env.Imports.ImportWorkTime(CsvFile(WorkTimeHeader, line));
        Assert.Equal(expected, imp.Rows![0].Status);
    }

    [Fact]
    public async Task WorkTime_I2_RealizationHeaderIsRejected() =>
        await Expect.Error(() => new TestEnv().Imports.ImportWorkTime(CsvFile(RealizationHeader, "EW-1;2026-10-01;08:00;16:00;")),
            ErrorKind.Validation, ErrorCodes.I2InvalidHeader, "file");
}
