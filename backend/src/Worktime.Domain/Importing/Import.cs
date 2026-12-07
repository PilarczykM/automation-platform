namespace Worktime.Domain.Importing;

public static class RowStatus
{
    public const string Ok = "OK";
    public const string InvalidData = "BLEDNE_DANE";
    public const string EmployeeNotFound = "PRACOWNIK_NIE_ISTNIEJE";
    public const string EmployeeInactive = "PRACOWNIK_NIEAKTYWNY";
    public const string RealizationExists = "REALIZACJA_JUZ_ISTNIEJE";
    public const string NoRealization = "BRAK_REALIZACJI";
    public const string DuplicateInFile = "DUPLIKAT_W_PLIKU";
}

public static class ImportKind
{
    public const string Realizations = "REALIZATIONS";
    public const string WorkTime = "WORK_TIME";
}

public sealed record RowResult(int Line, string Raw, string Status, string Message);

public sealed record ImportSummary(int Total, int Ok, int Errors, int Skipped);

public sealed record Import(
    long Id,
    string Kind,
    string FileName,
    string UserLogin,
    DateTimeOffset CreatedAt,
    ImportSummary Summary,
    IReadOnlyList<RowResult>? Rows)
{
    public static Import Create(string kind, string fileName, string userLogin, DateTimeOffset at, IReadOnlyList<RowResult> rows)
    {
        int ok = 0, errors = 0, skipped = 0;
        foreach (var r in rows)
        {
            switch (r.Status)
            {
                case RowStatus.Ok: ok++; break;
                case RowStatus.DuplicateInFile: skipped++; break;
                default: errors++; break;
            }
        }
        return new Import(0, kind, fileName, userLogin, at, new ImportSummary(rows.Count, ok, errors, skipped), rows);
    }
}
