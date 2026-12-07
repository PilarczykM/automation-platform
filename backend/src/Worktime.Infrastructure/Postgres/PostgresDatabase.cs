using System.Reflection;
using Dapper;
using Npgsql;
using Worktime.Application;

namespace Worktime.Infrastructure.Postgres;

public sealed class PostgresDatabase : ITxManager, IDataResetter, IAsyncDisposable
{
    private readonly NpgsqlDataSource _dataSource;
    private readonly AsyncLocal<NpgsqlTransaction?> _currentTransaction = new();

    public PostgresDatabase(string connectionString)
    {
        _dataSource = NpgsqlDataSource.Create(connectionString);
        Employees = new PostgresEmployeeRepository(this);
        Realizations = new PostgresRealizationRepository(this);
        Imports = new PostgresImportRepository(this);
        Users = new PostgresUserRepository(this);
    }

    public IEmployeeRepository Employees { get; }
    public IRealizationRepository Realizations { get; }
    public IImportRepository Imports { get; }
    public IUserRepository Users { get; }

    public static async Task<PostgresDatabase> Connect(string connectionString, int attempts, TimeSpan delay, CancellationToken ct = default)
    {
        for (var attempt = 1; ; attempt++)
        {
            var db = new PostgresDatabase(connectionString);
            try
            {
                await db.Ping(ct);
                return db;
            }
            catch (Exception) when (attempt < attempts)
            {
                await db.DisposeAsync();
                await Task.Delay(delay, ct);
            }
            catch
            {
                await db.DisposeAsync();
                throw;
            }
        }
    }

    public async Task Ping(CancellationToken ct = default)
    {
        await using var connection = await _dataSource.OpenConnectionAsync(ct);
        await using var command = new NpgsqlCommand("SELECT 1", connection);
        await command.ExecuteScalarAsync(ct);
    }

    public async Task Migrate(CancellationToken ct = default)
    {
        await using var connection = await _dataSource.OpenConnectionAsync(ct);
        await connection.ExecuteAsync(new CommandDefinition(
            "CREATE TABLE IF NOT EXISTS schema_migrations (version TEXT PRIMARY KEY, applied_at TIMESTAMPTZ NOT NULL DEFAULT now())",
            cancellationToken: ct));
        var applied = (await connection.QueryAsync<string>(new CommandDefinition(
            "SELECT version FROM schema_migrations", cancellationToken: ct))).ToHashSet(StringComparer.Ordinal);

        var assembly = typeof(PostgresDatabase).Assembly;
        var scripts = assembly.GetManifestResourceNames()
            .Where(n => n.StartsWith("Migrations.", StringComparison.Ordinal) && n.EndsWith(".sql", StringComparison.Ordinal))
            .Order(StringComparer.Ordinal);
        foreach (var resource in scripts)
        {
            var version = resource["Migrations.".Length..^".sql".Length];
            if (applied.Contains(version))
            {
                continue;
            }
            var sql = await ReadResource(assembly, resource);
            await using var tx = await connection.BeginTransactionAsync(ct);
            await connection.ExecuteAsync(new CommandDefinition(sql, transaction: tx, cancellationToken: ct));
            await connection.ExecuteAsync(new CommandDefinition(
                "INSERT INTO schema_migrations (version) VALUES (@version)", new { version }, tx, cancellationToken: ct));
            await tx.CommitAsync(ct);
        }
    }

    private static async Task<string> ReadResource(Assembly assembly, string name)
    {
        await using var stream = assembly.GetManifestResourceStream(name)!;
        using var reader = new StreamReader(stream);
        return await reader.ReadToEndAsync();
    }

    public async Task WithinTx(Func<Task> fn, CancellationToken ct = default)
    {
        if (_currentTransaction.Value is not null)
        {
            await fn();
            return;
        }
        await using var connection = await _dataSource.OpenConnectionAsync(ct);
        await using var tx = await connection.BeginTransactionAsync(ct);
        _currentTransaction.Value = tx;
        try
        {
            await fn();
            await tx.CommitAsync(ct);
        }
        catch
        {
            await tx.RollbackAsync(CancellationToken.None);
            throw;
        }
        finally
        {
            _currentTransaction.Value = null;
        }
    }

    public Task Reset(CancellationToken ct = default) =>
        Run((c, tx) => c.ExecuteAsync(new CommandDefinition(
            "TRUNCATE import_rows, imports, realizations, employees RESTART IDENTITY", transaction: tx, cancellationToken: ct)));

    internal async Task<T> Run<T>(Func<NpgsqlConnection, NpgsqlTransaction?, Task<T>> work)
    {
        var tx = _currentTransaction.Value;
        if (tx is not null)
        {
            return await work(tx.Connection!, tx);
        }
        await using var connection = await _dataSource.OpenConnectionAsync();
        return await work(connection, null);
    }

    public Task<int> RunRaw(Func<NpgsqlConnection, Task<int>> work) => Run((c, _) => work(c));

    internal static string? UniqueViolation(Exception e) =>
        e is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } pg ? pg.ConstraintName : null;

    public ValueTask DisposeAsync() => _dataSource.DisposeAsync();
}
