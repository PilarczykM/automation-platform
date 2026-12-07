using Worktime.Domain.Calendar;
using Worktime.Domain.Errors;

namespace Worktime.Domain.Realizations;

public sealed record RealizationSnapshot(long Id, long EmployeeId, DateOnly Date, TimeRange Plan, TimeRange? Actual, string Comment);

public readonly record struct EditField(bool Present, string Value)
{
    public static EditField Set(string? value) => new(true, value ?? "");
    public static EditField Absent => default;
}

public sealed record EditInput
{
    public EditField PlanFrom { get; init; }
    public EditField PlanTo { get; init; }
    public EditField ActualFrom { get; init; }
    public EditField ActualTo { get; init; }
    public EditField Comment { get; init; }
}

public sealed class Realization
{
    private Realization(long id, long employeeId, DateOnly date, TimeRange plan, TimeRange? actual, string comment)
    {
        Id = id;
        EmployeeId = employeeId;
        Date = date;
        Plan = plan;
        Actual = actual;
        Comment = comment;
    }

    public long Id { get; }
    public long EmployeeId { get; }
    public DateOnly Date { get; }
    public TimeRange Plan { get; private set; }
    public TimeRange? Actual { get; private set; }
    public string Comment { get; private set; }

    public static Realization Create(long employeeId, DateOnly date, TimeRange plan, TimeRange? actual, string? comment) =>
        new(0, employeeId, date, plan, actual, (comment ?? "").Trim());

    public static Realization Restore(RealizationSnapshot s)
    {
        var r = Create(s.EmployeeId, s.Date, s.Plan, s.Actual, s.Comment);
        return r.WithId(s.Id);
    }

    public RealizationSnapshot Snapshot() => new(Id, EmployeeId, Date, Plan, Actual, Comment);

    public Realization WithId(long id) => new(id, EmployeeId, Date, Plan, Actual, Comment);

    public Realization Edit(EditInput input)
    {
        var curActFrom = Actual?.From.ToString() ?? "";
        var curActTo = Actual?.To.ToString() ?? "";
        var plan = ParsePlan(Pick(input.PlanFrom, Plan.From.ToString()), Pick(input.PlanTo, Plan.To.ToString()));
        var actual = ParseActual(Pick(input.ActualFrom, curActFrom), Pick(input.ActualTo, curActTo));
        var comment = input.Comment.Present ? input.Comment.Value.Trim() : Comment;
        return new Realization(Id, EmployeeId, Date, plan, actual, comment);
    }

    public void ApplyWorkTime(TimeRange actual) => Actual = actual;

    private static string Pick(EditField f, string current) => f.Present ? f.Value.Trim() : current;

    public static TimeRange ParsePlan(string? from, string? to)
    {
        from = (from ?? "").Trim();
        to = (to ?? "").Trim();
        if (from.Length == 0)
        {
            throw AppError.Validation(ErrorCodes.Required, "planFrom", "Godzina „Plan od” jest wymagana.");
        }
        if (to.Length == 0)
        {
            throw AppError.Validation(ErrorCodes.Required, "planTo", "Godzina „Plan do” jest wymagana.");
        }
        return ParseRange(from, to, "planFrom", "planTo", ErrorCodes.R4PlanEndNotAfterStart,
            "„Plan do” musi być późniejsze niż „Plan od”.");
    }

    public static TimeRange? ParseActual(string? from, string? to)
    {
        from = (from ?? "").Trim();
        to = (to ?? "").Trim();
        if (from.Length == 0 && to.Length == 0)
        {
            return null;
        }
        if (from.Length == 0)
        {
            throw AppError.Validation(ErrorCodes.R5ActualIncomplete, "actualFrom",
                "„Realizacja od” i „Realizacja do” podaje się razem albo wcale.");
        }
        if (to.Length == 0)
        {
            throw AppError.Validation(ErrorCodes.R5ActualIncomplete, "actualTo",
                "„Realizacja od” i „Realizacja do” podaje się razem albo wcale.");
        }
        return ParseRange(from, to, "actualFrom", "actualTo", ErrorCodes.R4ActualEndNotAfter,
            "„Realizacja do” musi być późniejsze niż „Realizacja od”.");
    }

    private static TimeRange ParseRange(string from, string to, string fromField, string toField, string r4Code, string r4Message)
    {
        TimeOfDay f, t;
        try
        {
            f = TimeOfDay.Parse(from);
        }
        catch (AppError e)
        {
            throw e.InField(fromField);
        }
        try
        {
            t = TimeOfDay.Parse(to);
        }
        catch (AppError e)
        {
            throw e.InField(toField);
        }
        try
        {
            return TimeRange.Create(f, t);
        }
        catch (EndNotAfterStartException)
        {
            throw AppError.Validation(r4Code, toField, r4Message);
        }
    }
}
