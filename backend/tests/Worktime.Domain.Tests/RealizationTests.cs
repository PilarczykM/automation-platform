using Worktime.Domain.Calendar;
using Worktime.Domain.Errors;
using Worktime.Domain.Realizations;

namespace Worktime.Domain.Tests;

public class RealizationTests
{
    private static TimeRange Plan(string from, string to) => Realization.ParsePlan(from, to);

    private static Realization New(string comment = "", TimeRange? actual = null) =>
        Realization.Create(1, Dates.Parse("2026-10-01"), Plan("08:00", "16:00"), actual, comment);

    private static Realization WithActual() => New(actual: Plan("08:00", "16:00"));

    [Fact]
    public void ParsePlan_ValidRange()
    {
        var r = Plan("08:00", "16:00");
        Assert.Equal("08:00", r.From.ToString());
        Assert.Equal("16:00", r.To.ToString());
    }

    [Theory]
    [InlineData("", "16:00", ErrorCodes.Required, "planFrom")]
    [InlineData("08:00", "", ErrorCodes.Required, "planTo")]
    [InlineData("8:00", "16:00", ErrorCodes.R9InvalidTime, "planFrom")]
    [InlineData("08:00", "24:00", ErrorCodes.R9InvalidTime, "planTo")]
    [InlineData("08:00", "08:00", ErrorCodes.R4PlanEndNotAfterStart, "planTo")]
    [InlineData("22:00", "06:00", ErrorCodes.R4PlanEndNotAfterStart, "planTo")]
    public void ParsePlan_Errors(string from, string to, string code, string field) =>
        Expect.Validation(() => Realization.ParsePlan(from, to), code, field);

    [Fact]
    public void ParseActual_BothEmptyMeansNoActual() => Assert.Null(Realization.ParseActual("", ""));

    [Theory]
    [InlineData("08:00", "", ErrorCodes.R5ActualIncomplete, "actualTo")]
    [InlineData("", "16:00", ErrorCodes.R5ActualIncomplete, "actualFrom")]
    [InlineData("08.00", "16:00", ErrorCodes.R9InvalidTime, "actualFrom")]
    [InlineData("08:00", "16:0", ErrorCodes.R9InvalidTime, "actualTo")]
    [InlineData("10:00", "10:00", ErrorCodes.R4ActualEndNotAfter, "actualTo")]
    public void ParseActual_Errors(string from, string to, string code, string field) =>
        Expect.Validation(() => Realization.ParseActual(from, to), code, field);

    [Fact]
    public void Create_TrimsComment()
    {
        var r = Realization.Create(7, Dates.Parse("2026-10-01"), Plan("08:00", "16:00"), null, "  uwaga  ");
        Assert.Equal("uwaga", r.Comment);
        Assert.Null(r.Actual);
        Assert.Equal(7, r.EmployeeId);
    }

    [Fact]
    public void Edit_ChangesOnlyProvidedFields()
    {
        var r = New("stary");
        var got = r.Edit(new EditInput { PlanTo = EditField.Set("17:00") });
        Assert.Equal("08:00", got.Plan.From.ToString());
        Assert.Equal("17:00", got.Plan.To.ToString());
        Assert.Equal("stary", got.Comment);
        Assert.Equal("16:00", r.Plan.To.ToString());
    }

    [Fact]
    public void Edit_R4_PlanMergedWithExistingMustStayValid() =>
        Expect.Validation(() => New().Edit(new EditInput { PlanFrom = EditField.Set("16:00") }),
            ErrorCodes.R4PlanEndNotAfterStart, "planTo");

    [Fact]
    public void Edit_PlanCannotBeCleared() =>
        Expect.Validation(() => New().Edit(new EditInput { PlanFrom = EditField.Set("") }), ErrorCodes.Required, "planFrom");

    [Fact]
    public void Edit_R5_SetBothActualTimes()
    {
        var got = New().Edit(new EditInput { ActualFrom = EditField.Set("08:05"), ActualTo = EditField.Set("16:10") });
        Assert.Equal("08:05", got.Actual!.Value.From.ToString());
        Assert.Equal("16:10", got.Actual!.Value.To.ToString());
    }

    [Fact]
    public void Edit_R5_SettingOnlyOneActualTimeIsRejected() =>
        Expect.Validation(() => New().Edit(new EditInput { ActualFrom = EditField.Set("08:05") }),
            ErrorCodes.R5ActualIncomplete, "actualTo");

    [Fact]
    public void Edit_R5_ClearingBothActualTimesIsAllowed() =>
        Assert.Null(WithActual().Edit(new EditInput { ActualFrom = EditField.Set(""), ActualTo = EditField.Set("") }).Actual);

    [Fact]
    public void Edit_R5_ClearingOnlyOneActualTimeIsRejected() =>
        Expect.Validation(() => WithActual().Edit(new EditInput { ActualTo = EditField.Set("") }),
            ErrorCodes.R5ActualIncomplete, "actualTo");

    [Fact]
    public void Edit_ChangingOneActualTimeKeepsTheOther()
    {
        var got = WithActual().Edit(new EditInput { ActualTo = EditField.Set("15:00") });
        Assert.Equal("08:00", got.Actual!.Value.From.ToString());
        Assert.Equal("15:00", got.Actual!.Value.To.ToString());
    }

    [Fact]
    public void Edit_CommentCanBeClearedAndIsTrimmed() =>
        Assert.Empty(New("x").Edit(new EditInput { Comment = EditField.Set("  ") }).Comment);

    [Fact]
    public void ApplyWorkTime_IC5_OverwritesActual()
    {
        var r = WithActual();
        r.ApplyWorkTime(Plan("09:00", "17:30"));
        Assert.Equal("09:00", r.Actual!.Value.From.ToString());
        Assert.Equal("17:30", r.Actual!.Value.To.ToString());
        Assert.Equal("08:00", r.Plan.From.ToString());
    }

    [Fact]
    public void ParsePlanAndActual_TrimWhitespace()
    {
        Assert.Equal("08:00", Realization.ParsePlan(" 08:00 ", "\t16:00").From.ToString());
        Assert.Equal("16:00", Realization.ParseActual(" 08:00", "16:00 ")!.Value.To.ToString());
        Assert.Null(Realization.ParseActual("  ", " "));
    }
}
