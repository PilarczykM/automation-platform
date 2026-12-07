using Worktime.Application;
using Worktime.Domain.Calendar;
using Worktime.Domain.Employees;
using Worktime.Domain.Importing;
using Worktime.Domain.Realizations;
using Worktime.Domain.Users;
using Xunit;

namespace Worktime.Testing.Contract;

public sealed record Repos(
    IEmployeeRepository Employees,
    IRealizationRepository Realizations,
    IImportRepository Imports,
    IUserRepository Users,
    IDataResetter Resetter,
    ITxManager Tx);

public abstract class RepositoryContract
{
    protected abstract Task<Repos> NewRepos();

    private static Employee NewEmployee(string reg, string card) =>
        Employee.Create(new NewEmployeeParams(reg, card, "Jan", "Kowalski"));

    private static Task<Employee> CreateEmployee(Repos r, string reg, string card) =>
        r.Employees.Create(NewEmployee(reg, card));

    private static DateOnly D(string s) => Dates.Parse(s);

    private static TimeRange Range(string from, string to) => Realization.ParsePlan(from, to);

    private static Realization NewRealization(long emp, string day, string comment = "k") =>
        Realization.Create(emp, D(day), Range("08:00", "16:00"), null, comment);


    [Fact]
    public async Task Employees_CreateAssignsId_GetReturnsSameState()
    {
        var r = await NewRepos();
        var created = await CreateEmployee(r, "EW-1", "RCP-1");
        Assert.NotEqual(0, created.Id);
        var got = await r.Employees.Get(created.Id);
        Assert.NotNull(got);
        Assert.Equal(created.Snapshot(), got.Snapshot());
        Assert.True(got.Active);
    }

    [Fact]
    public async Task Employees_GetMissingReturnsNull()
    {
        var r = await NewRepos();
        Assert.Null(await r.Employees.Get(999999));
    }

    [Fact]
    public async Task Employees_FindByKeysUsesP6Key()
    {
        var r = await NewRepos();
        var created = await CreateEmployee(r, "AbC1", "Card-X");
        Assert.Equal(created.Id, (await r.Employees.FindByRegistryKey("abc1"))?.Id);
        Assert.Equal(created.Id, (await r.Employees.FindByRcpKey("card-x"))?.Id);
        Assert.Null(await r.Employees.FindByRegistryKey("nope"));
        Assert.Null(await r.Employees.FindByRcpKey("nope"));
    }

    [Fact]
    public async Task Employees_WithoutCardIsNotFoundByEmptyKey()
    {
        var r = await NewRepos();
        await CreateEmployee(r, "EW-1", "");
        Assert.Null(await r.Employees.FindByRcpKey(""));
    }

    [Fact]
    public async Task Employees_DuplicateRegistryKeyThrows()
    {
        var r = await NewRepos();
        await CreateEmployee(r, "ABC1", "");
        await Assert.ThrowsAsync<DuplicateRegistryNumberException>(() => r.Employees.Create(NewEmployee("abc1 ", "")));
    }

    [Fact]
    public async Task Employees_DuplicateCardKeyThrows()
    {
        var r = await NewRepos();
        await CreateEmployee(r, "EW-1", "CARD");
        await Assert.ThrowsAsync<DuplicateRcpCardNumberException>(() => r.Employees.Create(NewEmployee("EW-2", "card")));
    }

    [Fact]
    public async Task Employees_ManyWithoutCard()
    {
        var r = await NewRepos();
        await CreateEmployee(r, "EW-1", "");
        await CreateEmployee(r, "EW-2", "");
    }

    [Fact]
    public async Task Employees_UpdateSavesActivity()
    {
        var r = await NewRepos();
        var e = await CreateEmployee(r, "EW-1", "");
        e.Deactivate();
        await r.Employees.Update(e);
        Assert.False((await r.Employees.Get(e.Id))!.Active);
    }

    [Fact]
    public async Task Employees_UpdateMissingThrows()
    {
        var r = await NewRepos();
        var e = NewEmployee("EW-1", "").WithId(424242);
        await Assert.ThrowsAsync<RecordNotFoundException>(() => r.Employees.Update(e));
    }

    [Fact]
    public async Task Employees_ListFiltersByActivityAndSortsById()
    {
        var r = await NewRepos();
        await CreateEmployee(r, "EW-1", "");
        var b = await CreateEmployee(r, "EW-2", "");
        await CreateEmployee(r, "EW-3", "");
        b.Deactivate();
        await r.Employees.Update(b);

        Assert.Equal(["EW-1", "EW-2", "EW-3"], Numbers(await r.Employees.List(new EmployeeFilter())));
        Assert.Equal(["EW-1", "EW-3"], Numbers(await r.Employees.List(new EmployeeFilter(true))));
        Assert.Equal(["EW-2"], Numbers(await r.Employees.List(new EmployeeFilter(false))));
    }


    [Fact]
    public async Task Realizations_CreateGetKeepsAllFields()
    {
        var r = await NewRepos();
        var e = await CreateEmployee(r, "EW-1", "");
        var created = await r.Realizations.Create(
            Realization.Create(e.Id, D("2026-10-01"), Range("08:00", "16:00"), Range("08:05", "15:55"), "komentarz"));
        Assert.NotEqual(0, created.Id);
        var got = await r.Realizations.Get(created.Id);
        Assert.Equal(created.Snapshot(), got!.Snapshot());
    }

    [Fact]
    public async Task Realizations_GetMissingReturnsNull()
    {
        var r = await NewRepos();
        Assert.Null(await r.Realizations.Get(987654));
    }

    [Fact]
    public async Task Realizations_SecondOnSameDayThrows()
    {
        var r = await NewRepos();
        var e = await CreateEmployee(r, "EW-1", "");
        await r.Realizations.Create(NewRealization(e.Id, "2026-10-01"));
        await Assert.ThrowsAsync<DuplicateRealizationException>(() => r.Realizations.Create(
            Realization.Create(e.Id, D("2026-10-01"), Range("09:00", "10:00"), null, "")));
    }

    [Fact]
    public async Task Realizations_FindByEmployeeAndDate()
    {
        var r = await NewRepos();
        var e = await CreateEmployee(r, "EW-1", "");
        var created = await r.Realizations.Create(NewRealization(e.Id, "2026-10-01"));
        Assert.Equal(created.Id, (await r.Realizations.FindByEmployeeAndDate(e.Id, D("2026-10-01")))?.Id);
        Assert.Null(await r.Realizations.FindByEmployeeAndDate(e.Id, D("2026-10-02")));
    }

    [Fact]
    public async Task Realizations_UpdateSavesPlanActualCommentAndClearing()
    {
        var r = await NewRepos();
        var e = await CreateEmployee(r, "EW-1", "");
        var created = await r.Realizations.Create(NewRealization(e.Id, "2026-10-01"));

        var edited = created.Edit(new EditInput
        {
            PlanFrom = EditField.Set("07:00"),
            ActualFrom = EditField.Set("07:10"),
            ActualTo = EditField.Set("15:00"),
            Comment = EditField.Set("nowy"),
        });
        await r.Realizations.Update(edited);
        var got = await r.Realizations.Get(created.Id);
        Assert.Equal(edited.Snapshot(), got!.Snapshot());

        var cleared = got.Edit(new EditInput { ActualFrom = EditField.Set(""), ActualTo = EditField.Set("") });
        await r.Realizations.Update(cleared);
        Assert.Null((await r.Realizations.Get(created.Id))!.Actual);
    }

    [Fact]
    public async Task Realizations_ListFiltersInclusiveAndSortsByDate()
    {
        var r = await NewRepos();
        var a = await CreateEmployee(r, "EW-1", "");
        var b = await CreateEmployee(r, "EW-2", "");
        await r.Realizations.Create(NewRealization(a.Id, "2026-10-03"));
        await r.Realizations.Create(NewRealization(a.Id, "2026-10-01"));
        await r.Realizations.Create(NewRealization(a.Id, "2026-10-05"));
        await r.Realizations.Create(NewRealization(b.Id, "2026-10-02"));

        Assert.Equal(["2026-10-01", "2026-10-02", "2026-10-03", "2026-10-05"],
            DatesOf(await r.Realizations.List(new RealizationFilter())));
        Assert.Equal(["2026-10-01", "2026-10-03", "2026-10-05"],
            DatesOf(await r.Realizations.List(new RealizationFilter(a.Id))));
        Assert.Equal(["2026-10-02", "2026-10-03"],
            DatesOf(await r.Realizations.List(new RealizationFilter(null, D("2026-10-02"), D("2026-10-03")))));
        Assert.Equal(["2026-10-03", "2026-10-05"],
            DatesOf(await r.Realizations.List(new RealizationFilter(a.Id, D("2026-10-02")))));
    }


    [Fact]
    public async Task Tx_ErrorRollsBack()
    {
        var r = await NewRepos();
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => r.Tx.WithinTx(async () =>
        {
            await r.Employees.Create(NewEmployee("EW-1", ""));
            throw new InvalidOperationException("boom");
        }));
        Assert.Equal("boom", ex.Message);
        Assert.Empty(await r.Employees.List(new EmployeeFilter()));
    }

    [Fact]
    public async Task Tx_SuccessCommits()
    {
        var r = await NewRepos();
        await r.Tx.WithinTx(async () => await r.Employees.Create(NewEmployee("EW-1", "")));
        Assert.Single(await r.Employees.List(new EmployeeFilter()));
    }


    private static readonly DateTimeOffset At = new(2026, 10, 1, 8, 30, 15, TimeSpan.Zero);

    private static readonly RowResult[] SampleRows =
    [
        new(2, "EW-1;2026-10-01;08:00;16:00;", RowStatus.Ok, "Zapisano."),
        new(4, "EW-1;2026-10-01;08:00;16:00;", RowStatus.DuplicateInFile, "Duplikat."),
        new(3, "x", RowStatus.InvalidData, "Zła liczba kolumn."),
    ];

    [Fact]
    public async Task Imports_SaveGetKeepsHeaderCountersAndRowsSortedByLine()
    {
        var r = await NewRepos();
        var saved = await r.Imports.Save(Import.Create(ImportKind.Realizations, "a.csv", "admin", At, SampleRows));
        Assert.NotEqual(0, saved.Id);

        var got = await r.Imports.Get(saved.Id);
        Assert.NotNull(got);
        Assert.Equal(saved.Id, got.Id);
        Assert.Equal(ImportKind.Realizations, got.Kind);
        Assert.Equal("a.csv", got.FileName);
        Assert.Equal("admin", got.UserLogin);
        Assert.Equal(At, got.CreatedAt);
        Assert.Equal(new ImportSummary(3, 1, 1, 1), got.Summary);
        Assert.Equal([2, 3, 4], got.Rows!.Select(x => x.Line));
        Assert.Equal(SampleRows[2], got.Rows![1]);
    }

    [Fact]
    public async Task Imports_WithoutRows()
    {
        var r = await NewRepos();
        var saved = await r.Imports.Save(Import.Create(ImportKind.WorkTime, "e.csv", "admin", At, []));
        var got = await r.Imports.Get(saved.Id);
        Assert.NotNull(got);
        Assert.Empty(got.Rows!);
        Assert.Equal(ImportKind.WorkTime, got.Kind);
    }

    [Fact]
    public async Task Imports_GetMissingReturnsNull()
    {
        var r = await NewRepos();
        Assert.Null(await r.Imports.Get(5555));
    }

    [Fact]
    public async Task Imports_ListNewestFirstWithCountersWithoutRows()
    {
        var r = await NewRepos();
        var first = await r.Imports.Save(Import.Create(ImportKind.Realizations, "1.csv", "admin", At, SampleRows));
        var second = await r.Imports.Save(Import.Create(ImportKind.WorkTime, "2.csv", "admin", At.AddMinutes(1), []));

        var list = await r.Imports.List();
        Assert.Equal(2, list.Count);
        Assert.Equal(second.Id, list[0].Id);
        Assert.Equal(first.Id, list[1].Id);
        Assert.Equal(3, list[1].Summary.Total);
        Assert.Null(list[1].Rows);
    }


    [Fact]
    public async Task Users_UpsertCreatesAndOverwrites()
    {
        var r = await NewRepos();
        await r.Users.Upsert(new User(0, "tester", "h1", Roles.Viewer));
        var first = await r.Users.FindByLogin("tester");
        Assert.NotNull(first);
        Assert.NotEqual(0, first.Id);
        Assert.Equal(Roles.Viewer, first.Role);

        await r.Users.Upsert(new User(0, "tester", "h2", Roles.Admin));
        var second = await r.Users.FindByLogin("tester");
        Assert.Equal(first.Id, second!.Id);
        Assert.Equal("h2", second.PasswordHash);
        Assert.Equal(Roles.Admin, second.Role);
    }

    [Fact]
    public async Task Users_FindMissingReturnsNull()
    {
        var r = await NewRepos();
        Assert.Null(await r.Users.FindByLogin("nobody"));
    }


    [Fact]
    public async Task Reset_ClearsDomainDataAndKeepsUsers()
    {
        var r = await NewRepos();
        await r.Users.Upsert(new User(0, "keep", "h", Roles.Admin));
        var e = await CreateEmployee(r, "EW-1", "C-1");
        await r.Realizations.Create(NewRealization(e.Id, "2026-10-01", ""));
        await r.Imports.Save(Import.Create(ImportKind.Realizations, "a.csv", "keep", DateTimeOffset.UtcNow,
            [new RowResult(2, "", RowStatus.Ok, "")]));

        await r.Resetter.Reset();

        Assert.Empty(await r.Employees.List(new EmployeeFilter()));
        Assert.Empty(await r.Realizations.List(new RealizationFilter()));
        Assert.Empty(await r.Imports.List());
        Assert.NotNull(await r.Users.FindByLogin("keep"));

        await CreateEmployee(r, "EW-1", "C-1");
    }

    private static List<string> Numbers(IEnumerable<Employee> es) => es.Select(e => e.RegistryNumber.Value).ToList();

    private static List<string> DatesOf(IEnumerable<Realization> rs) => rs.Select(r => Dates.Format(r.Date)).ToList();
}
