using System.Net;
using System.Text.Json;

namespace Worktime.Api.Tests;

public class EmployeesApiTests
{
    [Fact]
    public async Task CreateEmployee_201()
    {
        await using var app = await TestApp.Start();
        var res = await (await app.Admin()).Json(HttpMethod.Post, "/api/employees",
            new { registryNumber = " EW-1 ", rcpCardNumber = "RCP-1", firstName = "Jan", lastName = "Kowalski" });
        Assert.Equal(HttpStatusCode.Created, res.Status);
        var body = res.Object;
        Assert.NotEqual(0, body.GetProperty("id").GetInt64());
        Assert.Equal("EW-1", body.GetProperty("registryNumber").GetString());
        Assert.Equal("RCP-1", body.GetProperty("rcpCardNumber").GetString());
        Assert.True(body.GetProperty("active").GetBoolean());
        Assert.Equal("application/json; charset=utf-8", res.ContentHeaders!.ContentType!.ToString());
    }

    [Fact]
    public async Task CreateEmployee_WithoutCardReturnsNull()
    {
        await using var app = await TestApp.Start();
        var res = await (await app.Admin()).Json(HttpMethod.Post, "/api/employees",
            new { registryNumber = "EW-1", firstName = "A", lastName = "B" });
        Assert.Equal(HttpStatusCode.Created, res.Status);
        Assert.Equal(JsonValueKind.Null, res.Object.GetProperty("rcpCardNumber").ValueKind);
    }

    [Fact]
    public async Task CreateEmployee_KeepsPolishCharactersUnescaped()
    {
        await using var app = await TestApp.Start();
        var res = await (await app.Admin()).Json(HttpMethod.Post, "/api/employees",
            new { registryNumber = "EW-1", firstName = "Łucja", lastName = "Żółć" });
        Assert.Contains("\"firstName\":\"Łucja\"", res.Text);
        Assert.EndsWith("\n", res.Text);
    }

    public static TheoryData<string, string, HttpStatusCode, string, string> CreateErrors => new()
    {
        { "P1", """{"registryNumber":"abc1 ","firstName":"A","lastName":"B"}""", HttpStatusCode.Conflict, "P1_NUMER_EWIDENCYJNY_ZAJETY", "registryNumber" },
        { "P2", """{"registryNumber":"X","rcpCardNumber":"card-1","firstName":"A","lastName":"B"}""", HttpStatusCode.Conflict, "P2_NUMER_KARTY_ZAJETY", "rcpCardNumber" },
        { "P3 imię", """{"registryNumber":"X","firstName":"  ","lastName":"B"}""", HttpStatusCode.BadRequest, "P3_IMIE_PUSTE", "firstName" },
        { "P3 nazwisko", """{"registryNumber":"X","firstName":"A"}""", HttpStatusCode.BadRequest, "P3_NAZWISKO_PUSTE", "lastName" },
        { "brak numeru", """{"firstName":"A","lastName":"B"}""", HttpStatusCode.BadRequest, "WYMAGANE_POLE", "registryNumber" },
        { "null jako brak", """{"registryNumber":null,"firstName":"A","lastName":"B"}""", HttpStatusCode.BadRequest, "WYMAGANE_POLE", "registryNumber" },
        { "zły JSON", "{", HttpStatusCode.BadRequest, "NIEPOPRAWNE_ZADANIE", "" },
        { "zły typ pola", """{"registryNumber": 5, "firstName": "A", "lastName": "B"}""", HttpStatusCode.BadRequest, "NIEPOPRAWNE_ZADANIE", "" },
    };

    [Theory]
    [MemberData(nameof(CreateErrors))]
    public async Task CreateEmployee_Errors(string name, string body, HttpStatusCode status, string code, string field)
    {
        await using var app = await TestApp.Start();
        var admin = await app.Admin();
        await admin.CreateEmployee("ABC1", "CARD-1");
        var res = await admin.Json(HttpMethod.Post, "/api/employees", body);
        Assert.True(res.Status == status, $"{name}: {res.Text}");
        Assert.Equal(code, res.ErrorCode);
        Assert.Equal(field, res.ErrorField);
    }

    [Fact]
    public async Task GetEmployee()
    {
        await using var app = await TestApp.Start();
        var admin = await app.Admin();
        var id = await admin.CreateEmployee("EW-1");

        var res = await admin.Get($"/api/employees/{id}");
        Assert.Equal(HttpStatusCode.OK, res.Status);
        Assert.Equal("EW-1", res.Object.GetProperty("registryNumber").GetString());
        Assert.Equal(HttpStatusCode.OK, (await admin.Get($"/api/employees/+{id}")).Status);
        Assert.Equal(HttpStatusCode.OK, (await admin.Get($"/api/employees/00{id}")).Status);

        foreach (var path in new[] { "/api/employees/999", "/api/employees/abc", "/api/employees/0", "/api/employees/-1" })
        {
            res = await admin.Get(path);
            Assert.True(res.Status == HttpStatusCode.NotFound, path);
            Assert.Equal("NIE_ZNALEZIONO", res.ErrorCode);
            Assert.Equal("Pracownik nie istnieje.", res.Json.GetProperty("error").GetProperty("message").GetString());
        }
    }

    [Fact]
    public async Task ActivateDeactivate_P4_P5()
    {
        await using var app = await TestApp.Start();
        var admin = await app.Admin();
        var id = await admin.CreateEmployee("EW-1", "C-1");

        var res = await admin.Json(HttpMethod.Post, $"/api/employees/{id}/deactivate", null);
        Assert.Equal(HttpStatusCode.OK, res.Status);
        Assert.False(res.Object.GetProperty("active").GetBoolean());
        Assert.Equal("C-1", res.Object.GetProperty("rcpCardNumber").GetString());

        res = await admin.Json(HttpMethod.Post, $"/api/employees/{id}/activate", null);
        Assert.Equal(HttpStatusCode.OK, res.Status);
        Assert.True(res.Object.GetProperty("active").GetBoolean());

        res = await admin.Json(HttpMethod.Post, "/api/employees/999/activate", null);
        Assert.Equal(HttpStatusCode.NotFound, res.Status);
    }

    [Fact]
    public async Task ListEmployees_FilterActive()
    {
        await using var app = await TestApp.Start();
        var admin = await app.Admin();
        await admin.CreateEmployee("EW-1");
        var id = await admin.CreateEmployee("EW-2");
        await admin.Json(HttpMethod.Post, $"/api/employees/{id}/deactivate", null);

        Assert.Equal(2, (await admin.Get("/api/employees")).List.Count);
        var active = (await admin.Get("/api/employees?active=true")).List;
        Assert.Equal("EW-1", Assert.Single(active).GetProperty("registryNumber").GetString());
        var inactive = (await admin.Get("/api/employees?active=F")).List;
        Assert.Equal("EW-2", Assert.Single(inactive).GetProperty("registryNumber").GetString());

        var res = await admin.Get("/api/employees?active=maybe");
        Assert.Equal(HttpStatusCode.BadRequest, res.Status);
        Assert.Equal("active", res.ErrorField);
    }

    [Fact]
    public async Task ListEmployees_EmptyIsArray()
    {
        await using var app = await TestApp.Start();
        Assert.Equal("[]\n", (await (await app.Admin()).Get("/api/employees")).Text);
    }

    [Fact]
    public async Task UnexpectedErrorIs500WithoutDetails()
    {
        await using var app = await TestApp.Start(employees: inner => new BrokenEmployees(inner));
        var res = await (await app.Admin()).Get("/api/employees");
        Assert.Equal(HttpStatusCode.InternalServerError, res.Status);
        Assert.Equal("BLAD_SERWERA", res.ErrorCode);
        Assert.DoesNotContain("secret", res.Text);
    }
}
