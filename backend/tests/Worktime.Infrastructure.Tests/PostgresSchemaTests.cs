using Dapper;
using Npgsql;

namespace Worktime.Infrastructure.Tests;

[Collection(PostgresCollection.Name)]
[Trait("Category", "Integration")]
public sealed class PostgresSchemaTests(PostgresFixture postgres)
{
    [Fact]
    public async Task MigrateIsIdempotent()
    {
        var db = await postgres.NewMigratedDatabase();
        await db.Migrate();
        await db.Ping();
    }

    [Fact]
    public async Task SchemaRejectsHalfFilledActual()
    {
        var db = await postgres.NewMigratedDatabase();
        var employee = await db.Employees.Create(Domain.Employees.Employee.Create(new("EW-1", "", "Jan", "Kowalski")));
        var ex = await Assert.ThrowsAsync<PostgresException>(() => db.WithinTx(async () =>
        {
            await db.Realizations.List(new Application.RealizationFilter());
            await ExecuteRaw(db, employee.Id);
        }));
        Assert.Equal(PostgresErrorCodes.CheckViolation, ex.SqlState);
    }

    private static Task ExecuteRaw(Postgres.PostgresDatabase db, long employeeId) =>
        db.RunRaw(c => c.ExecuteAsync(
            "INSERT INTO realizations (employee_id, work_date, plan_from, plan_to, actual_from) VALUES (@employeeId, DATE '2026-10-01', TIME '08:00', TIME '16:00', TIME '08:00')",
            new { employeeId }));
}
