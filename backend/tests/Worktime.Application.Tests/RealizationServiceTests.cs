using Worktime.Domain.Calendar;
using Worktime.Domain.Errors;
using Worktime.Domain.Realizations;
using Worktime.Testing.Fakes;
using static Worktime.Application.Tests.TestEnv;

namespace Worktime.Application.Tests;

public class RealizationServiceTests
{
    [Fact]
    public async Task Create_Single()
    {
        var env = new TestEnv();
        var emp = await env.AddEmployee("EW-1");
        var got = await env.Realizations.Create(Single(emp.Id, "2026-10-01") with
        {
            ActualFrom = "08:10",
            ActualTo = "15:50",
            Comment = "uwaga",
        });
        var r = Assert.Single(got);
        Assert.NotEqual(0, r.Id);
        Assert.Equal("2026-10-01", Dates.Format(r.Date));
        Assert.Equal("08:00", r.Plan.From.ToString());
        Assert.Equal("15:50", r.Actual!.Value.To.ToString());
        Assert.Equal("uwaga", r.Comment);
    }

    [Fact]
    public async Task Create_RangeCreatesOnePerDayWithSamePlan()
    {
        var env = new TestEnv();
        var emp = await env.AddEmployee("EW-1");
        var got = await env.Realizations.Create(Ranged(emp.Id, "2026-10-30", "2026-11-02"));
        Assert.Equal(["2026-10-30", "2026-10-31", "2026-11-01", "2026-11-02"], got.Select(r => Dates.Format(r.Date)));
        Assert.All(got, r =>
        {
            Assert.Equal("08:00", r.Plan.From.ToString());
            Assert.Equal("16:00", r.Plan.To.ToString());
        });
    }

    [Fact]
    public async Task Create_R8_RangeOf31DaysOkAnd32Rejected()
    {
        var env = new TestEnv();
        var emp = await env.AddEmployee("EW-1");
        Assert.Equal(31, (await env.Realizations.Create(Ranged(emp.Id, "2026-01-01", "2026-01-31"))).Count);
        await Expect.Error(() => env.Realizations.Create(Ranged(emp.Id, "2026-03-01", "2026-04-01")),
            ErrorKind.Validation, ErrorCodes.R8DateRangeTooLong, "dateTo");
    }

    [Fact]
    public async Task Create_R6_ReversedRange()
    {
        var env = new TestEnv();
        var emp = await env.AddEmployee("EW-1");
        await Expect.Error(() => env.Realizations.Create(Ranged(emp.Id, "2026-10-05", "2026-10-04")),
            ErrorKind.Validation, ErrorCodes.R6DateRangeReversed, "dateTo");
    }

    [Fact]
    public async Task Create_InputValidation()
    {
        var env = new TestEnv();
        var id = (await env.AddEmployee("EW-1")).Id;
        (CreateRealization Cmd, string Code, string Field)[] cases =
        [
            (Single(0, "2026-10-01"), ErrorCodes.Required, "employeeId"),
            (new CreateRealization { EmployeeId = id, PlanFrom = "08:00", PlanTo = "16:00" }, ErrorCodes.Required, "date"),
            (Single(id, "2026-10-01") with { DateFrom = "2026-10-01" }, ErrorCodes.InvalidBody, "date"),
            (Ranged(id, "2026-10-01", ""), ErrorCodes.Required, "dateTo"),
            (Ranged(id, "", "2026-10-01"), ErrorCodes.Required, "dateFrom"),
            (Single(id, "2026-10-32"), ErrorCodes.InvalidDate, "date"),
            (Ranged(id, "01.10.2026", "2026-10-02"), ErrorCodes.InvalidDate, "dateFrom"),
            (Single(id, "2026-10-01") with { PlanFrom = "8:00" }, ErrorCodes.R9InvalidTime, "planFrom"),
            (Single(id, "2026-10-01") with { PlanTo = "08:00" }, ErrorCodes.R4PlanEndNotAfterStart, "planTo"),
            (Single(id, "2026-10-01") with { ActualFrom = "08:00" }, ErrorCodes.R5ActualIncomplete, "actualTo"),
        ];
        foreach (var (cmd, code, field) in cases)
        {
            await Expect.Error(() => env.Realizations.Create(cmd), ErrorKind.Validation, code, field);
        }
        Assert.Equal(0, await env.CountRealizations());
    }

    [Fact]
    public async Task Create_R1_UnknownEmployeeIsNotFound() =>
        await Expect.Error(() => new TestEnv().Realizations.Create(Single(777, "2026-10-01")),
            ErrorKind.NotFound, ErrorCodes.R1EmployeeNotFound, "employeeId");

    [Fact]
    public async Task Create_ValidationBeforeR1() =>
        await Expect.Error(() => new TestEnv().Realizations.Create(Single(777, "2026-10-01") with { PlanTo = "25:00" }),
            ErrorKind.Validation, ErrorCodes.R9InvalidTime, "planTo");

    [Fact]
    public async Task Create_R2_InactiveEmployeeIsConflict()
    {
        var env = new TestEnv();
        var emp = await env.AddInactiveEmployee("EW-1");
        await Expect.Error(() => env.Realizations.Create(Single(emp.Id, "2026-10-01")),
            ErrorKind.Conflict, ErrorCodes.R2EmployeeInactive, "employeeId");
    }

    [Fact]
    public async Task Create_R3_SecondOnSameDayIsConflict()
    {
        var env = new TestEnv();
        var emp = await env.AddEmployee("EW-1");
        await env.Realizations.Create(Single(emp.Id, "2026-10-01"));
        var e = await Expect.Error(() => env.Realizations.Create(Single(emp.Id, "2026-10-01")),
            ErrorKind.Conflict, ErrorCodes.R3RealizationExists, "date");
        Assert.Contains("2026-10-01", e.Message);
    }

    [Fact]
    public async Task Create_R3_OtherEmployeeSameDayIsFine()
    {
        var env = new TestEnv();
        var a = await env.AddEmployee("EW-1");
        var b = await env.AddEmployee("EW-2");
        await env.Realizations.Create(Single(a.Id, "2026-10-01"));
        await env.Realizations.Create(Single(b.Id, "2026-10-01"));
    }

    [Fact]
    public async Task Create_R3_RangeWithOneOccupiedDayCreatesNothing()
    {
        var env = new TestEnv();
        var emp = await env.AddEmployee("EW-1");
        await env.Realizations.Create(Single(emp.Id, "2026-10-03"));
        var e = await Expect.Error(() => env.Realizations.Create(Ranged(emp.Id, "2026-10-01", "2026-10-05")),
            ErrorKind.Conflict, ErrorCodes.R3RealizationExists, "dateFrom");
        Assert.Contains("2026-10-03", e.Message);
        Assert.Equal(1, await env.CountRealizations());
    }

    private sealed class FailingRealizations(IRealizationRepository inner, int failAfter) : IRealizationRepository
    {
        private int _calls;

        public Task<Realization> Create(Realization r, CancellationToken ct = default) =>
            ++_calls > failAfter ? Task.FromException<Realization>(new InvalidOperationException("db down")) : inner.Create(r, ct);

        public Task Update(Realization r, CancellationToken ct = default) => inner.Update(r, ct);
        public Task<Realization?> Get(long id, CancellationToken ct = default) => inner.Get(id, ct);
        public Task<Realization?> FindByEmployeeAndDate(long employeeId, DateOnly date, CancellationToken ct = default) =>
            inner.FindByEmployeeAndDate(employeeId, date, ct);
        public Task<IReadOnlyList<Realization>> List(RealizationFilter filter, CancellationToken ct = default) => inner.List(filter, ct);
    }

    [Fact]
    public async Task Create_RangeIsAtomicOnMidwayFailure()
    {
        var store = new InMemoryStore();
        var emp = await new EmployeeService(store.Employees, store).Create(new CreateEmployee("EW-1", "", "A", "B"));
        var service = new RealizationService(store.Employees, new FailingRealizations(store.Realizations, 2), store);

        await Assert.ThrowsAsync<InvalidOperationException>(() => service.Create(Ranged(emp.Id, "2026-10-01", "2026-10-05")));
        Assert.Empty(await store.Realizations.List(new RealizationFilter()));
    }

    [Fact]
    public async Task Edit_Succeeds()
    {
        var env = new TestEnv();
        var emp = await env.AddEmployee("EW-1");
        var created = await env.Realizations.Create(Single(emp.Id, "2026-10-01"));
        var got = await env.Realizations.Edit(created[0].Id, new EditInput
        {
            ActualFrom = EditField.Set("08:00"),
            ActualTo = EditField.Set("12:00"),
            Comment = EditField.Set("krócej"),
        });
        Assert.Equal("12:00", got.Actual!.Value.To.ToString());
        Assert.Equal(got.Snapshot(), (await env.Realizations.Get(created[0].Id)).Snapshot());
    }

    [Fact]
    public async Task Edit_NotFound() =>
        await Expect.Error(() => new TestEnv().Realizations.Edit(4242, new EditInput()), ErrorKind.NotFound, ErrorCodes.NotFound, "");

    [Fact]
    public async Task Edit_R5_ValidationErrorNotSaved()
    {
        var env = new TestEnv();
        var emp = await env.AddEmployee("EW-1");
        var created = await env.Realizations.Create(Single(emp.Id, "2026-10-01"));
        await Expect.Error(() => env.Realizations.Edit(created[0].Id, new EditInput { ActualFrom = EditField.Set("08:00") }),
            ErrorKind.Validation, ErrorCodes.R5ActualIncomplete, "actualTo");
        Assert.Null((await env.Realizations.Get(created[0].Id)).Actual);
    }

    [Fact]
    public async Task Edit_R7_InactiveEmployeeIsConflictButStillReadable()
    {
        var env = new TestEnv();
        var emp = await env.AddEmployee("EW-1");
        var created = await env.Realizations.Create(Single(emp.Id, "2026-10-01"));
        await env.Employees.Deactivate(emp.Id);

        await Expect.Error(() => env.Realizations.Edit(created[0].Id, new EditInput { Comment = EditField.Set("x") }),
            ErrorKind.Conflict, ErrorCodes.R7EmployeeInactive, "");

        await env.Realizations.Get(created[0].Id);
        var item = Assert.Single(await env.Realizations.List(new ListRealizations()));
        Assert.False(item.Employee.Active);
    }

    [Fact]
    public async Task Edit_R7_IsCheckedBeforeDataValidation()
    {
        var env = new TestEnv();
        var emp = await env.AddEmployee("EW-1");
        var created = await env.Realizations.Create(Single(emp.Id, "2026-10-01"));
        await env.Employees.Deactivate(emp.Id);
        await Expect.Error(() => env.Realizations.Edit(created[0].Id, new EditInput { PlanFrom = EditField.Set("8:00") }),
            ErrorKind.Conflict, ErrorCodes.R7EmployeeInactive, "");
    }

    [Fact]
    public async Task List_FiltersAndJoinsEmployee()
    {
        var env = new TestEnv();
        var a = await env.AddEmployee("EW-1");
        var b = await env.AddEmployee("EW-2");
        await env.Realizations.Create(Ranged(a.Id, "2026-10-01", "2026-10-03"));
        await env.Realizations.Create(Single(b.Id, "2026-10-02"));

        var items = await env.Realizations.List(new ListRealizations(a.Id, "2026-10-02", "2026-10-03"));
        Assert.Equal(2, items.Count);
        Assert.Equal("2026-10-02", Dates.Format(items[0].Realization.Date));
        Assert.Equal("EW-1", items[0].Employee.RegistryNumber.Value);
    }

    [Fact]
    public async Task List_InvalidFilterDate() =>
        await Expect.Error(() => new TestEnv().Realizations.List(new ListRealizations(From: "jutro")),
            ErrorKind.Validation, ErrorCodes.InvalidDate, "from");

    [Fact]
    public async Task Create_TrimsDates()
    {
        var env = new TestEnv();
        var emp = await env.AddEmployee("EW-1");
        var got = await env.Realizations.Create(new CreateRealization
        {
            EmployeeId = emp.Id,
            DateFrom = " 2026-10-01",
            DateTo = "2026-10-02 ",
            PlanFrom = " 08:00 ",
            PlanTo = "16:00",
        });
        Assert.Equal(2, got.Count);
    }
}
