using Worktime.Domain.Calendar;
using Worktime.Domain.Employees;
using Worktime.Domain.Errors;
using Worktime.Domain.Importing;
using Worktime.Domain.Realizations;

namespace Worktime.Application;

public sealed record ImportFile(string FileName, string UserLogin, byte[] Content);

public sealed class ImportService(
    IEmployeeRepository employees,
    IRealizationRepository realizations,
    IImportRepository imports,
    ITxManager tx,
    IClock clock)
{
    private sealed record Outcome(string Status, string Message);

    public Task<Import> ImportRealizations(ImportFile f, CancellationToken ct = default) =>
        Run(f, ImportKind.Realizations, Csv.RealizationHeader, RealizationRow, ct);

    public Task<Import> ImportWorkTime(ImportFile f, CancellationToken ct = default) =>
        Run(f, ImportKind.WorkTime, Csv.WorkTimeHeader, WorkTimeRow, ct);

    private async Task<Import> Run(
        ImportFile f,
        string kind,
        IReadOnlyList<string> header,
        Func<IReadOnlyList<string>, CancellationToken, Task<Outcome>> handle,
        CancellationToken ct)
    {
        var rows = Csv.Parse(f.Content, header);
        Import? saved = null;
        await tx.WithinTx(async () =>
        {
            var dedup = new Deduplicator();
            var results = new List<RowResult>(rows.Count);
            foreach (var row in rows)
            {
                Outcome outcome = dedup.Seen(row.Values)
                    ? new(RowStatus.DuplicateInFile, "Ten sam numer i data wystąpiły wcześniej w pliku; wiersz pominięto.")
                    : await handle(row.Values, ct);
                results.Add(new RowResult(row.Line, row.Raw, outcome.Status, outcome.Message));
            }
            saved = await imports.Save(Import.Create(kind, f.FileName, f.UserLogin, clock.Now, results), ct);
        }, ct);
        return saved!;
    }

    private async Task<Outcome> RealizationRow(IReadOnlyList<string> values, CancellationToken ct)
    {
        RealizationRow row;
        try
        {
            row = Rows.ParseRealization(values);
        }
        catch (InvalidRowException e)
        {
            return new(RowStatus.InvalidData, e.Message);
        }
        var (emp, outcome) = await ActiveEmployee(
            k => employees.FindByRegistryKey(k, ct), EmployeeNumber.NumberKey(row.RegistryNumber), "numerze ewidencyjnym");
        if (outcome is not null)
        {
            return outcome;
        }
        var exists = new Outcome(RowStatus.RealizationExists, $"Pracownik ma już realizację w dniu {Dates.Format(row.Date)}.");
        if (await realizations.FindByEmployeeAndDate(emp!.Id, row.Date, ct) is not null)
        {
            return exists;
        }
        try
        {
            await realizations.Create(Realization.Create(emp.Id, row.Date, row.Plan, null, row.Comment), ct);
        }
        catch (DuplicateRealizationException)
        {
            return exists;
        }
        return new(RowStatus.Ok, "Realizacja zapisana.");
    }

    private async Task<Outcome> WorkTimeRow(IReadOnlyList<string> values, CancellationToken ct)
    {
        WorkTimeRow row;
        try
        {
            row = Rows.ParseWorkTime(values);
        }
        catch (InvalidRowException e)
        {
            return new(RowStatus.InvalidData, e.Message);
        }
        var (emp, outcome) = await ActiveEmployee(
            k => employees.FindByRcpKey(k, ct), EmployeeNumber.NumberKey(row.RcpCardNumber), "numerze karty RCP");
        if (outcome is not null)
        {
            return outcome;
        }
        var r = await realizations.FindByEmployeeAndDate(emp!.Id, row.Date, ct);
        if (r is null)
        {
            return new(RowStatus.NoRealization, $"Pracownik nie ma realizacji w dniu {Dates.Format(row.Date)}.");
        }
        r.ApplyWorkTime(row.Actual);
        await realizations.Update(r, ct);
        return new(RowStatus.Ok, "Czas pracy zapisany w realizacji.");
    }

    private static async Task<(Employee? Employee, Outcome? Outcome)> ActiveEmployee(
        Func<string, Task<Employee?>> find, string key, string what)
    {
        var emp = await find(key);
        if (emp is null)
        {
            return (null, new(RowStatus.EmployeeNotFound, $"Nie znaleziono pracownika o podanym {what}."));
        }
        if (!emp.Active)
        {
            return (null, new(RowStatus.EmployeeInactive, "Pracownik jest nieaktywny."));
        }
        return (emp, null);
    }

    public Task<IReadOnlyList<Import>> List(CancellationToken ct = default) => imports.List(ct);

    public async Task<Import> Get(long id, CancellationToken ct = default) =>
        await imports.Get(id, ct) ?? throw AppError.NotFound(ErrorCodes.NotFound, "", "Import nie istnieje.");
}
