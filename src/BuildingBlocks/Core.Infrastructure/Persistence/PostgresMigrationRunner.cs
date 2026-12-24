using Npgsql;

namespace Core.Infrastructure.Persistence;

public static class PostgresMigrationRunner
{
    private const long AdvisoryLockKey = 704_202_601L;
    private const string SchemaMigrationsTableSql = """
        CREATE TABLE IF NOT EXISTS schema_migrations (
            filename TEXT PRIMARY KEY,
            applied_at TIMESTAMPTZ NOT NULL DEFAULT NOW()
        );
        """;

    public static async Task ApplyAsync(
        NpgsqlDataSource dataSource,
        string migrationsDirectory,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(dataSource);
        ArgumentException.ThrowIfNullOrWhiteSpace(migrationsDirectory);

        if (!Directory.Exists(migrationsDirectory))
        {
            throw new DirectoryNotFoundException($"No existe el directorio de migraciones: {migrationsDirectory}");
        }

        string[] files = Directory
            .GetFiles(migrationsDirectory, "*.sql", SearchOption.TopDirectoryOnly)
            .OrderBy(path => Path.GetFileName(path), StringComparer.Ordinal)
            .ToArray();

        await using NpgsqlConnection connection = await dataSource.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using NpgsqlTransaction transaction = await connection.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            await ExecuteAsync(
                connection, transaction, parameter: null, "SELECT pg_advisory_xact_lock(@lock_key)", cancellationToken, AdvisoryLockKey)
                .ConfigureAwait(false);
            await ExecuteAsync(connection, transaction, parameter: null, SchemaMigrationsTableSql, cancellationToken)
                .ConfigureAwait(false);

            HashSet<string> applied = await LoadAppliedAsync(connection, transaction, cancellationToken).ConfigureAwait(false);
            foreach (string file in files)
            {
                string filename = Path.GetFileName(file);
                if (applied.Contains(filename))
                {
                    continue;
                }

                string sql = NormalizeScript(await File.ReadAllTextAsync(file, cancellationToken).ConfigureAwait(false));
                if (!string.IsNullOrWhiteSpace(sql))
                {
                    await ExecuteAsync(connection, transaction, parameter: null, sql, cancellationToken)
                        .ConfigureAwait(false);
                }

                await RecordAppliedAsync(connection, transaction, filename, cancellationToken).ConfigureAwait(false);
            }

            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken).ConfigureAwait(false);
            throw;
        }
    }

    private static async Task ExecuteAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        object? parameter,
        string sql,
        CancellationToken cancellationToken,
        long? lockKey = null)
    {
        await using var command = new NpgsqlCommand(sql, connection, transaction);
        if (lockKey.HasValue)
        {
            command.Parameters.AddWithValue("lock_key", lockKey.Value);
        }
        else if (parameter is not null)
        {
            command.Parameters.AddWithValue("parameter", parameter);
        }

        await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    private static async Task<HashSet<string>> LoadAppliedAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        CancellationToken cancellationToken)
    {
        var applied = new HashSet<string>(StringComparer.Ordinal);
        await using var command = new NpgsqlCommand("SELECT filename FROM schema_migrations", connection, transaction);
        await using NpgsqlDataReader reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            applied.Add(reader.GetString(0));
        }

        return applied;
    }

    private static async Task RecordAppliedAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        string filename,
        CancellationToken cancellationToken)
    {
        await using var command = new NpgsqlCommand(
            "INSERT INTO schema_migrations (filename) VALUES (@filename) ON CONFLICT (filename) DO NOTHING",
            connection,
            transaction);
        command.Parameters.AddWithValue("filename", filename);
        await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    private static string NormalizeScript(string sql)
    {
        const string BeginStatement = "BEGIN;";
        const string CommitStatement = "COMMIT;";

        string script = sql.Trim();
        if (script.StartsWith(BeginStatement, StringComparison.OrdinalIgnoreCase))
        {
            script = script[BeginStatement.Length..].TrimStart();
        }

        if (script.EndsWith(CommitStatement, StringComparison.OrdinalIgnoreCase))
        {
            script = script[..^CommitStatement.Length].TrimEnd();
        }

        return script;
    }
}
