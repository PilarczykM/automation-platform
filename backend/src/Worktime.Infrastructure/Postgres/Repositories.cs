using Dapper;
using Npgsql;
using NpgsqlTypes;
using Worktime.Application;
using Worktime.Domain.Calendar;
using Worktime.Domain.Employees;
using Worktime.Domain.Importing;
using Worktime.Domain.Realizations;
using Worktime.Domain.Users;

namespace Worktime.Infrastructure.Postgres;

internal sealed class PostgresEmployeeRepository(PostgresDatabase db) : IEmployeeRepository
{
    private const string Columns = "id, registry_number, rcp_card_number, first_name, last_name, active";

    private sealed record Row(long id, string registry_number, string? rcp_card_number, string first_name, string last_name, bool active)
    {
        public Employee ToEmployee() =>
            Employee.Restore(new EmployeeSnapshot(id, registry_number, rcp_card_number ?? "", first_name, last_name, active));
    }

    private static object Parameters(Employee e) => new
    {
        id = e.Id,
        registry_number = e.RegistryNumber.Value,
        registry_key = e.RegistryNumber.Key,
        rcp_card_number = e.RcpCardNumber.IsEmpty ? null : e.RcpCardNumber.Value,
        rcp_key = e.RcpCardNumber.IsEmpty ? null : e.RcpCardNumber.Key,
        first_name = e.FirstName,
        last_name = e.LastName,
        active = e.Active,
    };

    public async Task<Employee> Create(Employee e, CancellationToken ct = default)
    {
        try
        {
            var id = await db.Run((c, tx) => c.ExecuteScalarAsync<long>(new CommandDefinition(
                """
                INSERT INTO employees (registry_number, registry_key, rcp_card_number, rcp_key, first_name, last_name, active)
                VALUES (@registry_number, @registry_key, @rcp_card_number, @rcp_key, @first_name, @last_name, @active)
                RETURNING id
                """, Parameters(e), tx, cancellationToken: ct)));
            return e.WithId(id);
        }
        catch (PostgresException ex) when (PostgresDatabase.UniqueViolation(ex) == "employees_registry_key_key")
        {
            throw new DuplicateRegistryNumberException();
        }
        catch (PostgresException ex) when (PostgresDatabase.UniqueViolation(ex) == "employees_rcp_key_key")
        {
            throw new DuplicateRcpCardNumberException();
        }
    }

    public async Task Update(Employee e, CancellationToken ct = default)
    {
        var affected = await db.Run((c, tx) => c.ExecuteAsync(new CommandDefinition(
            """
            UPDATE employees
            SET registry_number = @registry_number, registry_key = @registry_key, rcp_card_number = @rcp_card_number,
                rcp_key = @rcp_key, first_name = @first_name, last_name = @last_name, active = @active
            WHERE id = @id
            """, Parameters(e), tx, cancellationToken: ct)));
        if (affected == 0)
        {
            throw new RecordNotFoundException();
        }
    }

    public Task<Employee?> Get(long id, CancellationToken ct = default) =>
        QuerySingle($"SELECT {Columns} FROM employees WHERE id = @value", id, ct);

    public Task<Employee?> FindByRegistryKey(string key, CancellationToken ct = default) =>
        QuerySingle($"SELECT {Columns} FROM employees WHERE registry_key = @value", key, ct);

    public Task<Employee?> FindByRcpKey(string key, CancellationToken ct = default) =>
        QuerySingle($"SELECT {Columns} FROM employees WHERE rcp_key = @value", key, ct);

    private async Task<Employee?> QuerySingle(string sql, object value, CancellationToken ct)
    {
        var row = await db.Run((c, tx) => c.QuerySingleOrDefaultAsync<Row>(new CommandDefinition(sql, new { value }, tx, cancellationToken: ct)));
        return row?.ToEmployee();
    }

    public async Task<IReadOnlyList<Employee>> List(EmployeeFilter filter, CancellationToken ct = default)
    {
        var rows = await db.Run((c, tx) => c.QueryAsync<Row>(new CommandDefinition(
            $"SELECT {Columns} FROM employees WHERE @active::boolean IS NULL OR active = @active ORDER BY id",
            new { active = filter.Active }, tx, cancellationToken: ct)));
        return rows.Select(r => r.ToEmployee()).ToList();
    }
}

internal sealed class PostgresRealizationRepository(PostgresDatabase db) : IRealizationRepository
{
    private const string Columns = "id, employee_id, work_date, plan_from, plan_to, actual_from, actual_to, comment";

    private sealed record Row(long id, long employee_id, DateOnly work_date, TimeOnly plan_from, TimeOnly plan_to, TimeOnly? actual_from, TimeOnly? actual_to, string comment)
    {
        public Realization ToRealization()
        {
            var plan = TimeRange.Create(ToTime(plan_from), ToTime(plan_to));
            TimeRange? actual = actual_from is { } f && actual_to is { } t ? TimeRange.Create(ToTime(f), ToTime(t)) : null;
            return Realization.Restore(new RealizationSnapshot(id, employee_id, work_date, plan, actual, comment));
        }

        private static TimeOfDay ToTime(TimeOnly value) => TimeOfDay.FromMinutes(value.Hour * 60 + value.Minute);
    }

    private static TimeOnly ToTimeOnly(TimeOfDay t) => new(t.Minutes / 60, t.Minutes % 60);

    private static DynamicParameters Parameters(Realization r)
    {
        var p = new DynamicParameters();
        p.Add("id", r.Id);
        p.Add("employee_id", r.EmployeeId);
        p.Add("work_date", r.Date, System.Data.DbType.Date);
        p.Add("plan_from", ToTimeOnly(r.Plan.From), System.Data.DbType.Time);
        p.Add("plan_to", ToTimeOnly(r.Plan.To), System.Data.DbType.Time);
        p.Add("actual_from", r.Actual is { } a1 ? ToTimeOnly(a1.From) : null, System.Data.DbType.Time);
        p.Add("actual_to", r.Actual is { } a2 ? ToTimeOnly(a2.To) : null, System.Data.DbType.Time);
        p.Add("comment", r.Comment);
        return p;
    }

    public async Task<Realization> Create(Realization r, CancellationToken ct = default)
    {
        try
        {
            var id = await db.Run((c, tx) => c.ExecuteScalarAsync<long>(new CommandDefinition(
                """
                INSERT INTO realizations (employee_id, work_date, plan_from, plan_to, actual_from, actual_to, comment)
                VALUES (@employee_id, @work_date, @plan_from, @plan_to, @actual_from, @actual_to, @comment)
                RETURNING id
                """, Parameters(r), tx, cancellationToken: ct)));
            return r.WithId(id);
        }
        catch (PostgresException ex) when (PostgresDatabase.UniqueViolation(ex) == "realizations_employee_date_key")
        {
            throw new DuplicateRealizationException();
        }
    }

    public async Task Update(Realization r, CancellationToken ct = default)
    {
        var affected = await db.Run((c, tx) => c.ExecuteAsync(new CommandDefinition(
            """
            UPDATE realizations
            SET plan_from = @plan_from, plan_to = @plan_to, actual_from = @actual_from, actual_to = @actual_to, comment = @comment
            WHERE id = @id
            """, Parameters(r), tx, cancellationToken: ct)));
        if (affected == 0)
        {
            throw new RecordNotFoundException();
        }
    }

    public async Task<Realization?> Get(long id, CancellationToken ct = default)
    {
        var row = await db.Run((c, tx) => c.QuerySingleOrDefaultAsync<Row>(new CommandDefinition(
            $"SELECT {Columns} FROM realizations WHERE id = @id", new { id }, tx, cancellationToken: ct)));
        return row?.ToRealization();
    }

    public async Task<Realization?> FindByEmployeeAndDate(long employeeId, DateOnly date, CancellationToken ct = default)
    {
        var p = new DynamicParameters();
        p.Add("employee_id", employeeId);
        p.Add("work_date", date, System.Data.DbType.Date);
        var row = await db.Run((c, tx) => c.QuerySingleOrDefaultAsync<Row>(new CommandDefinition(
            $"SELECT {Columns} FROM realizations WHERE employee_id = @employee_id AND work_date = @work_date", p, tx, cancellationToken: ct)));
        return row?.ToRealization();
    }

    public async Task<IReadOnlyList<Realization>> List(RealizationFilter filter, CancellationToken ct = default)
    {
        var p = new DynamicParameters();
        p.Add("employee_id", filter.EmployeeId, System.Data.DbType.Int64);
        p.Add("date_from", filter.From, System.Data.DbType.Date);
        p.Add("date_to", filter.To, System.Data.DbType.Date);
        var rows = await db.Run((c, tx) => c.QueryAsync<Row>(new CommandDefinition(
            $"""
            SELECT {Columns} FROM realizations
            WHERE (@employee_id::bigint IS NULL OR employee_id = @employee_id)
              AND (@date_from::date IS NULL OR work_date >= @date_from)
              AND (@date_to::date IS NULL OR work_date <= @date_to)
            ORDER BY work_date, id
            """, p, tx, cancellationToken: ct)));
        return rows.Select(r => r.ToRealization()).ToList();
    }
}

internal sealed class PostgresImportRepository(PostgresDatabase db) : IImportRepository
{
    private const string Columns = "id, kind, file_name, user_login, created_at, total_count, ok_count, error_count, skipped_count";

    private sealed record Row(long id, string kind, string file_name, string user_login, DateTime created_at, int total_count, int ok_count, int error_count, int skipped_count)
    {
        public Import ToImport(IReadOnlyList<RowResult>? rows) => new(
            id, kind, file_name, user_login, new DateTimeOffset(DateTime.SpecifyKind(created_at, DateTimeKind.Utc)),
            new ImportSummary(total_count, ok_count, error_count, skipped_count), rows);
    }

    private sealed record LineRow(int line, string raw, string status, string message);

    public async Task<Import> Save(Import imp, CancellationToken ct = default)
    {
        long id = 0;
        await db.WithinTx(async () =>
        {
            id = await db.Run((c, tx) => c.ExecuteScalarAsync<long>(new CommandDefinition(
                """
                INSERT INTO imports (kind, file_name, user_login, created_at, total_count, ok_count, error_count, skipped_count)
                VALUES (@kind, @file_name, @user_login, @created_at, @total_count, @ok_count, @error_count, @skipped_count)
                RETURNING id
                """,
                new
                {
                    kind = imp.Kind,
                    file_name = imp.FileName,
                    user_login = imp.UserLogin,
                    created_at = imp.CreatedAt.UtcDateTime,
                    total_count = imp.Summary.Total,
                    ok_count = imp.Summary.Ok,
                    error_count = imp.Summary.Errors,
                    skipped_count = imp.Summary.Skipped,
                }, tx, cancellationToken: ct)));
            await db.Run(async (c, _) =>
            {
                await using var writer = await c.BeginBinaryImportAsync(
                    "COPY import_rows (import_id, line, raw, status, message) FROM STDIN (FORMAT BINARY)", ct);
                foreach (var row in imp.Rows ?? [])
                {
                    await writer.StartRowAsync(ct);
                    await writer.WriteAsync(id, NpgsqlDbType.Bigint, ct);
                    await writer.WriteAsync(row.Line, NpgsqlDbType.Integer, ct);
                    await writer.WriteAsync(row.Raw, NpgsqlDbType.Text, ct);
                    await writer.WriteAsync(row.Status, NpgsqlDbType.Text, ct);
                    await writer.WriteAsync(row.Message, NpgsqlDbType.Text, ct);
                }
                await writer.CompleteAsync(ct);
                return 0;
            });
        }, ct);
        return (await Get(id, ct))!;
    }

    public async Task<Import?> Get(long id, CancellationToken ct = default)
    {
        return await db.Run(async (c, tx) =>
        {
            var header = await c.QuerySingleOrDefaultAsync<Row>(new CommandDefinition(
                $"SELECT {Columns} FROM imports WHERE id = @id", new { id }, tx, cancellationToken: ct));
            if (header is null)
            {
                return null;
            }
            var lines = await c.QueryAsync<LineRow>(new CommandDefinition(
                "SELECT line, raw, status, message FROM import_rows WHERE import_id = @id ORDER BY line", new { id }, tx, cancellationToken: ct));
            return header.ToImport(lines.Select(l => new RowResult(l.line, l.raw, l.status, l.message)).ToList());
        });
    }

    public async Task<IReadOnlyList<Import>> List(CancellationToken ct = default)
    {
        var rows = await db.Run((c, tx) => c.QueryAsync<Row>(new CommandDefinition(
            $"SELECT {Columns} FROM imports ORDER BY id DESC", transaction: tx, cancellationToken: ct)));
        return rows.Select(r => r.ToImport(null)).ToList();
    }
}

internal sealed class PostgresUserRepository(PostgresDatabase db) : IUserRepository
{
    private sealed record Row(long id, string login, string password_hash, string role);

    public Task Upsert(User u, CancellationToken ct = default) =>
        db.Run((c, tx) => c.ExecuteAsync(new CommandDefinition(
            """
            INSERT INTO users (login, password_hash, role) VALUES (@login, @password_hash, @role)
            ON CONFLICT (login) DO UPDATE SET password_hash = EXCLUDED.password_hash, role = EXCLUDED.role
            """, new { login = u.Login, password_hash = u.PasswordHash, role = u.Role }, tx, cancellationToken: ct)));

    public async Task<User?> FindByLogin(string login, CancellationToken ct = default)
    {
        var row = await db.Run((c, tx) => c.QuerySingleOrDefaultAsync<Row>(new CommandDefinition(
            "SELECT id, login, password_hash, role FROM users WHERE login = @login", new { login }, tx, cancellationToken: ct)));
        return row is null ? null : new User(row.id, row.login, row.password_hash, Roles.Parse(row.role));
    }
}
