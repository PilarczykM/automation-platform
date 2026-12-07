using Worktime.Domain.Employees;
using Worktime.Domain.Errors;
using Worktime.Domain.Users;

namespace Worktime.Domain.Tests;

public class EmployeeTests
{
    private static NewEmployeeParams Valid => new("EW-001", "RCP-001", "Jan", "Kowalski");

    [Fact]
    public void Create_ActiveWithTrimmedValues()
    {
        var e = Employee.Create(new NewEmployeeParams("  EW-001 ", " RCP-1 ", " Jan ", " Kowalski "));
        Assert.True(e.Active);
        Assert.Equal("EW-001", e.RegistryNumber.Value);
        Assert.Equal("RCP-1", e.RcpCardNumber.Value);
        Assert.Equal("Jan", e.FirstName);
        Assert.Equal("Kowalski", e.LastName);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_RcpCardIsOptional(string card) =>
        Assert.True(Employee.Create(Valid with { RcpCardNumber = card }).RcpCardNumber.IsEmpty);

    [Theory]
    [InlineData("")]
    [InlineData("  \t")]
    public void Create_RegistryNumberIsRequired(string value) =>
        Expect.Validation(() => Employee.Create(Valid with { RegistryNumber = value }), ErrorCodes.Required, "registryNumber");

    [Theory]
    [InlineData("", "Kowalski", ErrorCodes.P3FirstNameEmpty, "firstName")]
    [InlineData("   ", "Kowalski", ErrorCodes.P3FirstNameEmpty, "firstName")]
    [InlineData("\t\n", "Kowalski", ErrorCodes.P3FirstNameEmpty, "firstName")]
    [InlineData("Jan", "", ErrorCodes.P3LastNameEmpty, "lastName")]
    [InlineData("Jan", "  ", ErrorCodes.P3LastNameEmpty, "lastName")]
    public void Create_P3_NamesCannotBeBlank(string first, string last, string code, string field) =>
        Expect.Validation(() => Employee.Create(Valid with { FirstName = first, LastName = last }), code, field);

    [Fact]
    public void NumberKey_P6_IgnoresCaseAndSurroundingWhitespace()
    {
        var a = EmployeeNumber.NumberKey("ABC1");
        Assert.Equal(a, EmployeeNumber.NumberKey("abc1"));
        Assert.Equal(a, EmployeeNumber.NumberKey("ABC1 "));
        Assert.Equal(a, EmployeeNumber.NumberKey("  aBc1\t"));
        Assert.NotEqual(a, EmployeeNumber.NumberKey("ABC 1"));
    }

    [Fact]
    public void Numbers_ExposeNormalizedKey()
    {
        var e = Employee.Create(Valid with { RegistryNumber = "AbC1", RcpCardNumber = "Card-X " });
        Assert.Equal("abc1", e.RegistryNumber.Key);
        Assert.Equal("card-x", e.RcpCardNumber.Key);
    }

    [Fact]
    public void DeactivateAndActivate_P4_P5_OnlyToggleFlag()
    {
        var e = Employee.Create(Valid);
        var before = e.Snapshot();
        e.Deactivate();
        Assert.False(e.Active);
        Assert.Equal(before with { Active = false }, e.Snapshot());
        e.Activate();
        Assert.Equal(before, e.Snapshot());
    }
}

public class UserTests
{
    [Fact]
    public void U2_OnlyAdminCanWrite()
    {
        Assert.True(Roles.CanWrite(Roles.Admin));
        Assert.False(Roles.CanWrite(Roles.Viewer));
        Assert.False(Roles.CanWrite(""));
    }

    [Fact]
    public void ParseRoleIsCaseSensitive()
    {
        Assert.Equal(Roles.Admin, Roles.Parse("ADMIN"));
        Assert.Throws<FormatException>(() => Roles.Parse("admin"));
    }

    [Fact]
    public void DefaultUsersMatchSpecification() =>
        Assert.Equal(
            [new UserSeed("admin", "admin123", Roles.Admin), new UserSeed("viewer", "viewer123", Roles.Viewer)],
            DefaultUsers.All);
}
