using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;
using NpgsqlTypes;

namespace SchoolCRM.Infrastructure.Persistence;

/// <summary>
/// Applies schema migrations under an exclusive PostgreSQL advisory lock.
/// </summary>
/// <remarks>
/// <para>
/// Entity Framework Core 10 with the Npgsql provider already locks the migrations history table
/// (<c>LOCK TABLE "__EFMigrationsHistory" IN ACCESS EXCLUSIVE MODE</c>) while a single migration runs,
/// but that lock is released after every migration commit and the list of pending migrations is computed
/// only once at the beginning of the run. Two concurrent migrators therefore serialize per migration and
/// still execute the same stale plan, which fails with a duplicate column or table error.
/// </para>
/// <para>
/// This helper adds the missing whole-run protection: an advisory lock is taken before the plan is
/// computed and is held until the run finishes. The second migrator waits, then re-reads the history
/// table and applies nothing.
/// </para>
/// <para>
/// PostgreSQL scopes advisory locks to the current database by itself, so one fixed key is enough:
/// the namespace <c>SCRM</c> and the scope of SchoolCRM schema migrations. Different databases never
/// block each other. The key is the same in every version that ships this helper.
/// </para>
/// <para>
/// The lock lives on a dedicated connection without pooling. That connection is a separate session
/// from the one the migrations run on: the session holding the advisory lock is opened, used and
/// closed by this helper, so the lifetime of the lock is explicit and does not depend on how a
/// connection pool treats a returned session.
/// </para>
/// </remarks>
public static class DatabaseMigrationLock
{
    /// <summary>Namespace of the SchoolCRM migration lock ("SCRM").</summary>
    internal const int NamespaceKey = 0x5343524D;

    /// <summary>Scope of the SchoolCRM migration lock inside one database.</summary>
    internal const int ScopeKey = 1;

    /// <summary>Runs the pending migrations while holding the exclusive migration lock.</summary>
    public static async Task MigrateAsync(AppDbContext db, CancellationToken token, ILogger? logger = null)
    {
        // The lock connection is disposed even when opening it or taking the lock fails.
        await using var connection = CreateLockConnection(db);
        await connection.OpenAsync(token);
        try
        {
            await AcquireAsync(connection, token);
            try
            {
                await db.Database.MigrateAsync(token);
            }
            finally
            {
                // The release failure is reported, but it never masks the error of the migration itself.
                await ReleaseAsync(connection, logger);
            }
        }
        finally
        {
            // The session ends here: a lock that could not be released explicitly is dropped by PostgreSQL.
            await connection.DisposeAsync();
        }
    }

    /// <summary>Creates the dedicated lock connection. Pooling is disabled on purpose.</summary>
    internal static NpgsqlConnection CreateLockConnection(AppDbContext db)
    {
        var connectionString = db.Database.GetConnectionString()
            ?? throw new InvalidOperationException("Строка подключения к базе данных не настроена.");
        return new NpgsqlConnection(new NpgsqlConnectionStringBuilder(connectionString) { Pooling = false }.ConnectionString);
    }

    /// <summary>Takes the exclusive migration lock of the current database.</summary>
    internal static async Task AcquireAsync(NpgsqlConnection connection, CancellationToken token)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT pg_advisory_lock(@namespace, @scope)";
        command.Parameters.Add(new NpgsqlParameter("namespace", NpgsqlDbType.Integer) { Value = NamespaceKey });
        command.Parameters.Add(new NpgsqlParameter("scope", NpgsqlDbType.Integer) { Value = ScopeKey });
        await command.ExecuteNonQueryAsync(token);
    }

    /// <summary>Releases the exclusive migration lock. Returns false when the release failed.</summary>
    internal static async Task<bool> ReleaseAsync(NpgsqlConnection connection, ILogger? logger)
    {
        try
        {
            await using var command = connection.CreateCommand();
            command.CommandText = "SELECT pg_advisory_unlock(@namespace, @scope)";
            command.Parameters.Add(new NpgsqlParameter("namespace", NpgsqlDbType.Integer) { Value = NamespaceKey });
            command.Parameters.Add(new NpgsqlParameter("scope", NpgsqlDbType.Integer) { Value = ScopeKey });
            await command.ExecuteNonQueryAsync(CancellationToken.None);
            return true;
        }
        catch (Exception exception) when (exception is NpgsqlException or InvalidOperationException or ObjectDisposedException)
        {
            // The connection is not pooled and is closed right after: the server drops the lock anyway.
            logger?.LogWarning("Не удалось снять advisory-блокировку миграции ({ExceptionType}); сессия будет закрыта и блокировка снята сервером.",
                exception.GetType().Name);
            return false;
        }
    }
}
