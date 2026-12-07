using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Worktime.Api.Tests;

public class RealizationsApiTests
{
    [Fact]
    public async Task CreateRealization_SingleAndRange()
    {
        await using var app = await TestApp.Start();
        var admin = await app.Admin();
        var id = await admin.CreateEmployee("EW-1");

        var res = await admin.Json(HttpMethod.Post, "/api/realizations",
            new { employeeId = id, date = "2026-10-01", planFrom = "08:00", planTo = "16:00", comment = "c" });
        Assert.Equal(HttpStatusCode.Created, res.Status);
        var created = Assert.Single(res.List);
        Assert.Equal("2026-10-01", created.GetProperty("date").GetString());
        Assert.Equal("08:00", created.GetProperty("planFrom").GetString());
        Assert.Equal(JsonValueKind.Null, created.GetProperty("actualFrom").ValueKind);
        Assert.Equal("c", created.GetProperty("comment").GetString());
        Assert.Equal(id, created.GetProperty("employeeId").GetInt64());
        Assert.False(created.TryGetProperty("employee", out _));

        res = await admin.Json(HttpMethod.Post, "/api/realizations",
            new { employeeId = id, dateFrom = "2026-10-02", dateTo = "2026-10-04", planFrom = "08:00", planTo = "16:00" });
        Assert.Equal(HttpStatusCode.Created, res.Status);
        Assert.Equal(3, res.List.Count);
    }

    public static TheoryData<string, string?, object?, HttpStatusCode, string> CreateErrors => new()
    {
        { "R1", "employeeId", 999, HttpStatusCode.NotFound, "R1_PRACOWNIK_NIE_ISTNIEJE" },
        { "R2", "employeeId", "off", HttpStatusCode.Conflict, "R2_PRACOWNIK_NIEAKTYWNY" },
        { "R3", "date", "2026-10-10", HttpStatusCode.Conflict, "R3_REALIZACJA_JUZ_ISTNIEJE" },
        { "R3 zakres", "range", "2026-10-08|2026-10-12", HttpStatusCode.Conflict, "R3_REALIZACJA_JUZ_ISTNIEJE" },
        { "R4", "planTo", "08:00", HttpStatusCode.BadRequest, "R4_PLAN_KONIEC_NIE_PO_POCZATKU" },
        { "R5", "actualFrom", "08:00", HttpStatusCode.BadRequest, "R5_REALIZACJA_NIEPELNA" },
        { "R6", "range", "2026-10-05|2026-10-04", HttpStatusCode.BadRequest, "R6_ZAKRES_DAT_ODWROCONY" },
        { "R8", "range", "2026-01-01|2026-02-01", HttpStatusCode.BadRequest, "R8_ZAKRES_ZA_DLUGI" },
        { "R9", "planFrom", "8:00", HttpStatusCode.BadRequest, "R9_ZLY_FORMAT_GODZINY" },
        { "brak pracownika", "employeeId", null, HttpStatusCode.BadRequest, "WYMAGANE_POLE" },
        { "zła data", "date", "2026-13-01", HttpStatusCode.BadRequest, "ZLY_FORMAT_DATY" },
        { "id jako tekst", "employeeId", "\"5\"", HttpStatusCode.BadRequest, "NIEPOPRAWNE_ZADANIE" },
        { "id ułamkowe", "employeeId", "1.0", HttpStatusCode.BadRequest, "NIEPOPRAWNE_ZADANIE" },
    };

    [Theory]
    [MemberData(nameof(CreateErrors))]
    public async Task CreateRealization_Errors(string name, string? key, object? value, HttpStatusCode status, string code)
    {
        await using var app = await TestApp.Start();
        var admin = await app.Admin();
        var id = await admin.CreateEmployee("EW-1");
        var off = await admin.CreateEmployee("EW-OFF");
        await admin.Json(HttpMethod.Post, $"/api/employees/{off}/deactivate", null);
        await admin.CreateRealization(id, "2026-10-10");

        var body = new JsonObject { ["employeeId"] = id, ["date"] = "2026-10-01", ["planFrom"] = "08:00", ["planTo"] = "16:00" };
        switch (key, value)
        {
            case ("range", string range):
                body.Remove("date");
                body["dateFrom"] = range.Split('|')[0];
                body["dateTo"] = range.Split('|')[1];
                break;
            case (_, null):
                body.Remove(key!);
                break;
            case ("employeeId", "off"):
                body["employeeId"] = off;
                break;
            case ("employeeId", string raw):
                body["employeeId"] = JsonNode.Parse(raw);
                break;
            case (_, int number):
                body[key!] = number;
                break;
            case (_, string text):
                body[key!] = text;
                break;
        }

        var res = await admin.Json(HttpMethod.Post, "/api/realizations", body.ToJsonString());

        Assert.True(res.Status == status, $"{name}: {res.Text}");
        Assert.Equal(code, res.ErrorCode);
        Assert.Single((await admin.Get("/api/realizations")).List);
    }

    [Fact]
    public async Task PatchRealization()
    {
        await using var app = await TestApp.Start();
        var admin = await app.Admin();
        var emp = await admin.CreateEmployee("EW-1");
        var id = await admin.CreateRealization(emp, "2026-10-01");
        var path = $"/api/realizations/{id}";

        var res = await admin.Json(HttpMethod.Patch, path, new { actualFrom = "08:05", actualTo = "15:55", comment = "ok" });
        Assert.Equal(HttpStatusCode.OK, res.Status);
        Assert.Equal("08:05", res.Object.GetProperty("actualFrom").GetString());
        Assert.Equal("08:00", res.Object.GetProperty("planFrom").GetString());
        Assert.Equal("EW-1", res.Object.GetProperty("employee").GetProperty("registryNumber").GetString());

        res = await admin.Json(HttpMethod.Patch, path, """{"actualTo":null}""");
        Assert.Equal(HttpStatusCode.BadRequest, res.Status);
        Assert.Equal("R5_REALIZACJA_NIEPELNA", res.ErrorCode);

        res = await admin.Json(HttpMethod.Patch, path, """{"actualFrom":null,"actualTo":null}""");
        Assert.Equal(HttpStatusCode.OK, res.Status);
        Assert.Equal(JsonValueKind.Null, res.Object.GetProperty("actualFrom").ValueKind);
        Assert.Equal("ok", res.Object.GetProperty("comment").GetString());

        res = await admin.Json(HttpMethod.Patch, path, """{"plan_from":"08:00"}""");
        Assert.Equal(HttpStatusCode.BadRequest, res.Status);
        Assert.Equal("NIEPOPRAWNE_ZADANIE", res.ErrorCode);
        Assert.Equal("Nieznane pole \"plan_from\".", res.Json.GetProperty("error").GetProperty("message").GetString());

        res = await admin.Json(HttpMethod.Patch, path, """{"PlanFrom":"08:00"}""");
        Assert.Equal(HttpStatusCode.BadRequest, res.Status);

        res = await admin.Json(HttpMethod.Patch, path, """{"planFrom":8}""");
        Assert.Equal(HttpStatusCode.BadRequest, res.Status);
        Assert.Equal("Pole \"planFrom\" musi być tekstem albo null.", res.Json.GetProperty("error").GetProperty("message").GetString());

        Assert.Equal(HttpStatusCode.OK, (await admin.Json(HttpMethod.Patch, path, "{}")).Status);
        Assert.Equal(HttpStatusCode.OK, (await admin.Json(HttpMethod.Patch, path, "null")).Status);

        res = await admin.Json(HttpMethod.Patch, "/api/realizations/999", new { comment = "x" });
        Assert.Equal(HttpStatusCode.NotFound, res.Status);
    }

    [Fact]
    public async Task PatchRealization_R7_InactiveEmployee()
    {
        await using var app = await TestApp.Start();
        var admin = await app.Admin();
        var emp = await admin.CreateEmployee("EW-1");
        var id = await admin.CreateRealization(emp, "2026-10-01");
        await admin.Json(HttpMethod.Post, $"/api/employees/{emp}/deactivate", null);

        var res = await admin.Json(HttpMethod.Patch, $"/api/realizations/{id}", new { comment = "x" });
        Assert.Equal(HttpStatusCode.Conflict, res.Status);
        Assert.Equal("R7_PRACOWNIK_NIEAKTYWNY", res.ErrorCode);

        res = await admin.Get($"/api/realizations/{id}");
        Assert.Equal(HttpStatusCode.OK, res.Status);
        Assert.False(res.Object.GetProperty("employee").GetProperty("active").GetBoolean());
    }

    [Fact]
    public async Task ListRealizations_Filters()
    {
        await using var app = await TestApp.Start();
        var admin = await app.Admin();
        var e1 = await admin.CreateEmployee("EW-1");
        var e2 = await admin.CreateEmployee("EW-2");
        foreach (var d in new[] { "2026-10-01", "2026-10-02", "2026-10-03" })
        {
            await admin.CreateRealization(e1, d);
        }
        await admin.CreateRealization(e2, "2026-10-02");

        Assert.Equal(4, (await admin.Get("/api/realizations")).List.Count);
        Assert.Equal(4, (await admin.Get("/api/realizations?employeeId=0&from=&to=")).List.Count);
        var got = (await admin.Get($"/api/realizations?employeeId={e1}&from=2026-10-02&to=2026-10-03")).List;
        Assert.Equal(2, got.Count);
        Assert.Equal("2026-10-02", got[0].GetProperty("date").GetString());
        Assert.Equal("EW-1", got[0].GetProperty("employee").GetProperty("registryNumber").GetString());

        var res = await admin.Get("/api/realizations?from=wczoraj");
        Assert.Equal(HttpStatusCode.BadRequest, res.Status);
        Assert.Equal("from", res.ErrorField);
        res = await admin.Get("/api/realizations?employeeId=x");
        Assert.Equal(HttpStatusCode.BadRequest, res.Status);
        Assert.Equal("employeeId", res.ErrorField);
    }
}
