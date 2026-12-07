using Worktime.Domain.Calendar;
using Worktime.Domain.Employees;
using Worktime.Domain.Errors;
using Worktime.Domain.Realizations;

namespace Worktime.Application;

public sealed record CreateRealization
{
    public long EmployeeId { get; init; }
    public string Date { get; init; } = "";
    public string DateFrom { get; init; } = "";
    public string DateTo { get; init; } = "";
    public string PlanFrom { get; init; } = "";
    public string PlanTo { get; init; } = "";
    public string ActualFrom { get; init; } = "";
    public string ActualTo { get; init; } = "";
    public string Comment { get; init; } = "";
}

public sealed record ListRealizations(long EmployeeId = 0, string From = "", string To = "");

public sealed record RealizationItem(Realization Realization, Employee Employee);

public sealed class RealizationService(IEmployeeRepository employees, IRealizationRepository realizations, ITxManager tx)
{
    public async Task<IReadOnlyList<Realization>> Create(CreateRealization cmd, CancellationToken ct = default)
    {
        if (cmd.EmployeeId == 0)
        {
            throw AppError.Validation(ErrorCodes.Required, "employeeId", "Pracownik jest wymagany.");
        }
        var (days, dateField) = ParseDays(cmd);
        var plan = Realization.ParsePlan(cmd.PlanFrom, cmd.PlanTo);
        var actual = Realization.ParseActual(cmd.ActualFrom, cmd.ActualTo);

        var created = new List<Realization>();
        await tx.WithinTx(async () =>
        {
            var emp = await employees.Get(cmd.EmployeeId, ct)
                ?? throw AppError.NotFound(ErrorCodes.R1EmployeeNotFound, "employeeId", "Pracownik nie istnieje.");
            if (!emp.Active)
            {
                throw AppError.Conflict(ErrorCodes.R2EmployeeInactive, "employeeId",
                    "Nie można dodać realizacji dla nieaktywnego pracownika.");
            }
            foreach (var d in days)
            {
                if (await realizations.FindByEmployeeAndDate(emp.Id, d, ct) is not null)
                {
                    throw RealizationExists(d, dateField);
                }
            }
            foreach (var d in days)
            {
                try
                {
                    created.Add(await realizations.Create(Realization.Create(emp.Id, d, plan, actual, cmd.Comment), ct));
                }
                catch (DuplicateRealizationException)
                {
                    throw RealizationExists(d, dateField);
                }
            }
        }, ct);
        return created;
    }

    private static AppError RealizationExists(DateOnly d, string field) =>
        AppError.Conflict(ErrorCodes.R3RealizationExists, field, $"Pracownik ma już realizację w dniu {Dates.Format(d)}.");

    private static (IReadOnlyList<DateOnly> Days, string Field) ParseDays(CreateRealization cmd)
    {
        var date = (cmd.Date ?? "").Trim();
        var from = (cmd.DateFrom ?? "").Trim();
        var to = (cmd.DateTo ?? "").Trim();
        var isRange = from.Length > 0 || to.Length > 0;
        if (date.Length > 0 && isRange)
        {
            throw AppError.Validation(ErrorCodes.InvalidBody, "date", "Podaj datę albo zakres dat, nie oba naraz.");
        }
        if (date.Length > 0)
        {
            return ([ParseDateField(date, "date")], "date");
        }
        if (!isRange)
        {
            throw AppError.Validation(ErrorCodes.Required, "date", "Data jest wymagana.");
        }
        if (from.Length == 0)
        {
            throw AppError.Validation(ErrorCodes.Required, "dateFrom", "Data „od” jest wymagana.");
        }
        if (to.Length == 0)
        {
            throw AppError.Validation(ErrorCodes.Required, "dateTo", "Data „do” jest wymagana.");
        }
        var f = ParseDateField(from, "dateFrom");
        var t = ParseDateField(to, "dateTo");
        return (DateRange.Create(f, t).Days(), "dateFrom");
    }

    private static DateOnly ParseDateField(string s, string field)
    {
        try
        {
            return Dates.Parse(s.Trim());
        }
        catch (AppError e)
        {
            throw e.InField(field);
        }
    }

    public async Task<Realization> Edit(long id, EditInput input, CancellationToken ct = default)
    {
        Realization? result = null;
        await tx.WithinTx(async () =>
        {
            var r = await Get(id, ct);
            var emp = await employees.Get(r.EmployeeId, ct) ?? throw new RecordNotFoundException();
            if (!emp.Active)
            {
                throw AppError.Conflict(ErrorCodes.R7EmployeeInactive, "",
                    "Realizacji nieaktywnego pracownika nie można edytować.");
            }
            var edited = r.Edit(input);
            result = edited;
            await realizations.Update(edited, ct);
        }, ct);
        return result!;
    }

    public async Task<Realization> Get(long id, CancellationToken ct = default) =>
        await realizations.Get(id, ct) ?? throw AppError.NotFound(ErrorCodes.NotFound, "", "Realizacja nie istnieje.");

    public async Task<RealizationItem> GetItem(long id, CancellationToken ct = default)
    {
        var r = await Get(id, ct);
        var emp = await employees.Get(r.EmployeeId, ct) ?? throw new RecordNotFoundException();
        return new RealizationItem(r, emp);
    }

    public async Task<IReadOnlyList<RealizationItem>> List(ListRealizations q, CancellationToken ct = default)
    {
        DateOnly? from = null, to = null;
        if ((q.From ?? "").Trim().Length > 0)
        {
            from = ParseDateField(q.From!, "from");
        }
        if ((q.To ?? "").Trim().Length > 0)
        {
            to = ParseDateField(q.To!, "to");
        }
        var filter = new RealizationFilter(q.EmployeeId != 0 ? q.EmployeeId : null, from, to);
        var rs = await realizations.List(filter, ct);
        var emps = await employees.List(new EmployeeFilter(), ct);
        var byId = emps.ToDictionary(e => e.Id);
        return rs.Select(r => new RealizationItem(r, byId[r.EmployeeId])).ToList();
    }
}
