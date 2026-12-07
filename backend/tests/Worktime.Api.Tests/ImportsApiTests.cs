using System.Net;
using System.Text;
using Microsoft.AspNetCore.Http;
using Worktime.Api.Http;
using Worktime.Domain.Errors;

namespace Worktime.Api.Tests;

public class ImportsApiTests
{
    [Fact]
    public async Task ImportRealizations_ReturnsSummaryAndRows()
    {
        await using var app = await TestApp.Start();
        var admin = await app.Admin();
        await admin.CreateEmployee("EW-1");
        var csv = "﻿NUMER_EWIDENCYJNY;DATA;PLAN_OD;PLAN_DO;KOMENTARZ\nEW-1;2026-10-01;08:00;16:00;\nEW-1;2026-10-01;08:00;16:00;\nEW-9;2026-10-01;08:00;16:00;\n";

        var res = await admin.Upload("/api/imports/realizations", "grafik.csv", csv);

        Assert.Equal(HttpStatusCode.OK, res.Status);
        var body = res.Object;
        Assert.Equal("grafik.csv", body.GetProperty("fileName").GetString());
        Assert.Equal("admin", body.GetProperty("userLogin").GetString());
        Assert.Equal("REALIZATIONS", body.GetProperty("kind").GetString());
        Assert.Equal("2026-10-01T09:00:00Z", body.GetProperty("createdAt").GetString());
        Assert.Equal("""{"total":3,"ok":1,"errors":1,"skipped":1}""", body.GetProperty("summary").GetRawText());
        var rows = body.GetProperty("rows").EnumerateArray().ToList();
        Assert.Equal("OK", rows[0].GetProperty("status").GetString());
        Assert.Equal("DUPLIKAT_W_PLIKU", rows[1].GetProperty("status").GetString());
        Assert.Equal("PRACOWNIK_NIE_ISTNIEJE", rows[2].GetProperty("status").GetString());
        Assert.Equal(4, rows[2].GetProperty("line").GetInt32());

        var detail = await admin.Get($"/api/imports/{body.GetProperty("id").GetInt64()}");
        Assert.Equal(HttpStatusCode.OK, detail.Status);
        Assert.Equal(3, detail.Object.GetProperty("rows").GetArrayLength());
        var list = (await admin.Get("/api/imports")).List;
        Assert.False(Assert.Single(list).TryGetProperty("rows", out _));
    }

    [Fact]
    public async Task ImportWithoutDataRows_OmitsRows()
    {
        await using var app = await TestApp.Start();
        var res = await (await app.Admin()).Upload("/api/imports/realizations", "x.csv", "NUMER_EWIDENCYJNY;DATA;PLAN_OD;PLAN_DO;KOMENTARZ\n");
        Assert.Equal(HttpStatusCode.OK, res.Status);
        Assert.False(res.Object.TryGetProperty("rows", out _));
    }

    [Fact]
    public async Task ImportWorkTime()
    {
        await using var app = await TestApp.Start();
        var admin = await app.Admin();
        var emp = await admin.CreateEmployee("EW-1", "CARD-1");
        var id = await admin.CreateRealization(emp, "2026-10-01");

        var res = await admin.Upload("/api/imports/work-time", "rcp.csv", "NUMER_KARTY_RCP;DATA;WEJSCIE;WYJSCIE\ncard-1;2026-10-01;07:59;16:01\n");

        Assert.Equal(HttpStatusCode.OK, res.Status);
        Assert.Equal("WORK_TIME", res.Object.GetProperty("kind").GetString());
        var r = (await admin.Get($"/api/realizations/{id}")).Object;
        Assert.Equal("07:59", r.GetProperty("actualFrom").GetString());
    }

    [Fact]
    public async Task Import_I2_Errors()
    {
        await using var app = await TestApp.Start();
        var admin = await app.Admin();

        var res = await admin.Upload("/api/imports/realizations", "x.csv", "");
        Assert.Equal(HttpStatusCode.BadRequest, res.Status);
        Assert.Equal("I2_PUSTY_PLIK", res.ErrorCode);

        res = await admin.Upload("/api/imports/work-time", "x.csv", "NUMER_EWIDENCYJNY;DATA;PLAN_OD;PLAN_DO;KOMENTARZ\n");
        Assert.Equal(HttpStatusCode.BadRequest, res.Status);
        Assert.Equal("I2_ZLY_NAGLOWEK", res.ErrorCode);

        res = await admin.Upload("/api/imports/realizations", "x.csv", new byte[] { 0xff, 0xfe, 0x00 });
        Assert.Equal(HttpStatusCode.BadRequest, res.Status);
        Assert.Equal("I2_ZLE_KODOWANIE", res.ErrorCode);

        res = await admin.Json(HttpMethod.Post, "/api/imports/realizations", new { });
        Assert.Equal(HttpStatusCode.BadRequest, res.Status);
        Assert.Equal("BRAK_PLIKU", res.ErrorCode);
        Assert.Equal("file", res.ErrorField);

        Assert.Empty((await admin.Get("/api/imports")).List);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.Get("/api/imports/1")).Status);
    }

    [Fact]
    public async Task Import_FileOverLimitIsRejected()
    {
        await using var app = await TestApp.Start();
        var content = Encoding.UTF8.GetBytes(new string('x', 5 * 1024 * 1024 + 1));
        var res = await (await app.Admin()).Upload("/api/imports/realizations", "big.csv", content);
        Assert.Equal(HttpStatusCode.BadRequest, res.Status);
        Assert.Equal("BRAK_PLIKU", res.ErrorCode);
        Assert.Equal("Plik jest za duży (limit 5 MB).", res.Json.GetProperty("error").GetProperty("message").GetString());
    }

    [Fact]
    public void StatusFor_MapsKindsToSpecCodes()
    {
        Assert.Equal(400, Responses.StatusFor(AppError.Validation("X", "", "m")));
        Assert.Equal(401, Responses.StatusFor(AppError.Unauthorized("X", "m")));
        Assert.Equal(403, Responses.StatusFor(AppError.Forbidden("X", "m")));
        Assert.Equal(404, Responses.StatusFor(AppError.NotFound("X", "", "m")));
        Assert.Equal(409, Responses.StatusFor(AppError.Conflict("X", "", "m")));
    }

    [Fact]
    public async Task WriteError_UsesSpecFormat()
    {
        var context = new DefaultHttpContext();
        context.Response.Body = new MemoryStream();

        await Responses.WriteError(context, AppError.Conflict(ErrorCodes.R3RealizationExists, "date", "Pracownik ma już realizację w dniu 2026-10-01."));

        Assert.Equal(409, context.Response.StatusCode);
        Assert.Equal("application/json; charset=utf-8", context.Response.ContentType);
        context.Response.Body.Position = 0;
        var text = await new StreamReader(context.Response.Body).ReadToEndAsync();
        Assert.Equal("""{"error":{"code":"R3_REALIZACJA_JUZ_ISTNIEJE","message":"Pracownik ma już realizację w dniu 2026-10-01.","field":"date"}}""" + "\n", text);
    }
}
