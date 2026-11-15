using Microsoft.EntityFrameworkCore;
using Npgsql;
using SchoolCRM.Infrastructure.Persistence;
using Xunit;

namespace SchoolCRM.IntegrationTests;

// Explicit schema migrations must be safe when two operators (or two containers) start them at the same time.
// Entity Framework Core 10 locks only the migrations history table and only for one migration at a time,
// so the whole run needs the additional advisory lock of DatabaseMigrationLock.
public sealed class MigrationLockTests
{
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(60);

    private static AppDbContext Context(string connectionString) =>
        new(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(connectionString).Options);

    // A database without any schema: the explicit migration command must create it.
    private static async Task<(string ConnectionString, Func<Task> Cleanup)> EmptyDatabaseAsync()
    {
        var configured = PostgreSqlTestConfiguration.GetConnectionString()
            ?? throw new InvalidOperationException("PostgreSQL test connection is required.");
        var admin = new NpgsqlConnectionStringBuilder(configured) { Database = "postgres", Pooling = false };
        var databaseName = "schoolcrm_auth_test_" + Guid.NewGuid().ToString("N");
        var isolated = new NpgsqlConnectionStringBuilder(configured) { Database = databaseName, Pooling = false };
        await using (var connection = new NpgsqlConnection(admin.ConnectionString))
        {
            await connection.OpenAsync();
            await using var command = new NpgsqlCommand($"CREATE DATABASE \"{databaseName}\"", connection);
            await command.ExecuteNonQueryAsync();
        }

        async Task Cleanup()
        {
            NpgsqlConnection.ClearPool(new NpgsqlConnection(isolated.ConnectionString));
            await using var connection = new NpgsqlConnection(admin.ConnectionString);
            await connection.OpenAsync();
            await using var command = new NpgsqlCommand($"DROP DATABASE \"{databaseName}\" WITH (FORCE)", connection);
            await command.ExecuteNonQueryAsync();
        }

        return (isolated.ConnectionString, Cleanup);
    }

    private static async Task<List<string>> AppliedAsync(string connectionString)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            "SELECT \"MigrationId\" FROM \"__EFMigrationsHistory\" ORDER BY \"MigrationId\"", connection);
        await using var reader = await command.ExecuteReaderAsync();
        var applied = new List<string>();
        while (await reader.ReadAsync()) applied.Add(reader.GetString(0));
        return applied;
    }

    private static async Task<List<string>> TableNamesAsync(string connectionString)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            "SELECT table_name FROM information_schema.tables WHERE table_schema = 'public' ORDER BY table_name", connection);
        await using var reader = await command.ExecuteReaderAsync();
        var tables = new List<string>();
        while (await reader.ReadAsync()) tables.Add(reader.GetString(0));
        return tables;
    }

    // Number of advisory locks of SchoolCRM in the current database.
    private static async Task<int> AdvisoryLockCountAsync(string connectionString)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        // pg_locks shows the whole cluster, so the current database is selected explicitly.
        await using var command = new NpgsqlCommand(
            "SELECT count(*)::text FROM pg_locks WHERE locktype = 'advisory' AND classid = @namespace AND objid = @scope"
            + " AND \"database\" = (SELECT oid FROM pg_database WHERE datname = current_database())",
            connection);
        command.Parameters.Add(new NpgsqlParameter("namespace", DatabaseMigrationLock.NamespaceKey));
        command.Parameters.Add(new NpgsqlParameter("scope", DatabaseMigrationLock.ScopeKey));
        return int.Parse((string)(await command.ExecuteScalarAsync())!);
    }

    private static void AssertSchemaIsComplete(IReadOnlyCollection<string> tables)
    {
        foreach (var expected in new[] { "__EFMigrationsHistory", "AspNetUsers", "AspNetRoles", "AspNetUserRoles",
            "Classrooms", "Equipment", "Tickets", "TicketAttachments", "WorkTasks", "TaskHistoryEntries" })
        {
            Assert.Contains(expected, tables);
        }
    }

    [PostgreSqlFact]
    public async Task ConcurrentRunsOnAFreshDatabaseApplyEveryMigrationExactlyOnce()
    {
        var (connectionString, cleanup) = await EmptyDatabaseAsync();
        try
        {
            await using var first = Context(connectionString);
            await using var second = Context(connectionString);

            // Two independent connections run the explicit migration command at the same time.
            await Task.WhenAll(
                DatabaseMigrationLock.MigrateAsync(first, CancellationToken.None),
                DatabaseMigrationLock.MigrateAsync(second, CancellationToken.None));

            var applied = await AppliedAsync(connectionString);
            Assert.Equal(11, applied.Count);
            Assert.Equal(applied.Count, applied.Distinct(StringComparer.Ordinal).Count());
            AssertSchemaIsComplete(await TableNamesAsync(connectionString));
            Assert.Equal(0, await AdvisoryLockCountAsync(connectionString));
        }
        finally
        {
            await cleanup();
        }
    }

    [PostgreSqlFact]
    public async Task TheSecondRunWaitsForTheFirstAndSucceedsAsNoOp()
    {
        var (connectionString, cleanup) = await EmptyDatabaseAsync();
        try
        {
            await using var holder = DatabaseMigrationLock.CreateLockConnection(Context(connectionString));
            await holder.OpenAsync();
            await DatabaseMigrationLock.AcquireAsync(holder, CancellationToken.None);

            await using var waiting = Context(connectionString);
            var migration = DatabaseMigrationLock.MigrateAsync(waiting, CancellationToken.None);
            var completed = await Task.WhenAny(migration, Task.Delay(TimeSpan.FromSeconds(3)));
            Assert.NotSame(migration, completed);
            Assert.False(migration.IsCompleted);

            await DatabaseMigrationLock.ReleaseAsync(holder, null);
            await holder.DisposeAsync();
            await migration.WaitAsync(Limit);

            var applied = await AppliedAsync(connectionString);
            Assert.Equal(11, applied.Count);
            Assert.Equal(applied.Count, applied.Distinct(StringComparer.Ordinal).Count());
            Assert.Equal(0, await AdvisoryLockCountAsync(connectionString));
        }
        finally
        {
            await cleanup();
        }
    }

    [PostgreSqlFact]
    public async Task ConcurrentRunsOnAnAlreadyMigratedDatabaseChangeNothing()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync();
        var appliedBefore = await AppliedAsync(database.ConnectionString);
        Assert.Equal(11, appliedBefore.Count);

        await using var first = Context(database.ConnectionString);
        await using var second = Context(database.ConnectionString);
        await Task.WhenAll(
            DatabaseMigrationLock.MigrateAsync(first, CancellationToken.None),
            DatabaseMigrationLock.MigrateAsync(second, CancellationToken.None));

        var appliedAfter = await AppliedAsync(database.ConnectionString);
        Assert.Equal(appliedBefore, appliedAfter);
        AssertSchemaIsComplete(await TableNamesAsync(database.ConnectionString));
        Assert.Equal(0, await AdvisoryLockCountAsync(database.ConnectionString));
    }

    [PostgreSqlFact]
    public async Task TheLockIsScopedToOneDatabaseByPostgresqlItself()
    {
        var (first, cleanupFirst) = await EmptyDatabaseAsync();
        var (second, cleanupSecond) = await EmptyDatabaseAsync();
        try
        {
            // The same key in two different databases: PostgreSQL scopes advisory locks per database.
            await using var holder = DatabaseMigrationLock.CreateLockConnection(Context(first));
            await holder.OpenAsync();
            await DatabaseMigrationLock.AcquireAsync(holder, CancellationToken.None);
            Assert.Equal(1, await AdvisoryLockCountAsync(first));
            Assert.Equal(0, await AdvisoryLockCountAsync(second));

            await using var other = Context(second);
            await DatabaseMigrationLock.MigrateAsync(other, CancellationToken.None);
            Assert.Equal(1, await AdvisoryLockCountAsync(first));
            Assert.Equal(0, await AdvisoryLockCountAsync(second));

            await DatabaseMigrationLock.ReleaseAsync(holder, null);
            await holder.DisposeAsync();
            Assert.Equal(0, await AdvisoryLockCountAsync(first));
        }
        finally
        {
            await cleanupFirst();
            await cleanupSecond();
        }
    }

    [PostgreSqlFact]
    public async Task AFailedMigrationReleasesTheLockAndKeepsTheError()
    {
        var (connectionString, cleanup) = await EmptyDatabaseAsync();
        try
        {
            // A conflicting table makes the first migration fail; the lock must not stay behind.
            await using (var connection = new NpgsqlConnection(connectionString))
            {
                await connection.OpenAsync();
                await using var command = new NpgsqlCommand("CREATE TABLE \"AspNetUsers\" (\"Id\" uuid)", connection);
                await command.ExecuteNonQueryAsync();
            }

            await using var database = Context(connectionString);
            await Assert.ThrowsAnyAsync<Exception>(() => DatabaseMigrationLock.MigrateAsync(database, CancellationToken.None));
            Assert.Equal(0, await AdvisoryLockCountAsync(connectionString));
        }
        finally
        {
            await cleanup();
        }
    }

    [PostgreSqlFact]
    public async Task CancellationWhileWaitingReleasesTheConnection()
    {
        var (connectionString, cleanup) = await EmptyDatabaseAsync();
        try
        {
            await using var holder = DatabaseMigrationLock.CreateLockConnection(Context(connectionString));
            await holder.OpenAsync();
            await DatabaseMigrationLock.AcquireAsync(holder, CancellationToken.None);

            using var cancellation = new CancellationTokenSource();
            await using var waiting = Context(connectionString);
            var migration = DatabaseMigrationLock.MigrateAsync(waiting, cancellation.Token);
            await Task.Delay(TimeSpan.FromSeconds(1));
            await cancellation.CancelAsync();

            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => migration);
            // Only the lock of the holder is left; the cancelled run left nothing behind.
            Assert.Equal(1, await AdvisoryLockCountAsync(connectionString));

            await DatabaseMigrationLock.ReleaseAsync(holder, null);
            await holder.DisposeAsync();
            Assert.Equal(0, await AdvisoryLockCountAsync(connectionString));
        }
        finally
        {
            await cleanup();
        }
    }

    [PostgreSqlFact]
    public async Task TheExplicitRunAlsoWorksWithAPreopenedContextConnection()
    {
        var (connectionString, cleanup) = await EmptyDatabaseAsync();
        try
        {
            await using var database = Context(connectionString);
            // A connection that is already open must not keep the advisory lock in the pool.
            await database.Database.OpenConnectionAsync();
            await DatabaseMigrationLock.MigrateAsync(database, CancellationToken.None);
            Assert.Equal(11, (await AppliedAsync(connectionString)).Count);
            Assert.Equal(0, await AdvisoryLockCountAsync(connectionString));
            await database.Database.CloseConnectionAsync();
        }
        finally
        {
            await cleanup();
        }
    }

    [PostgreSqlFact]
    public async Task ApplicationStartupDoesNotMigrateWithoutTheExplicitCommand()
    {
        var (connectionString, cleanup) = await EmptyDatabaseAsync();
        try
        {
            await using var factory = new AuthenticationTestFactory(connectionString);
            using var browser = factory.CreateBrowser();
            using var response = await browser.GetAsync("/api/health/ready");
            Assert.True(response.IsSuccessStatusCode);

            // Normal web startup must not create the schema on its own.
            Assert.Empty(await TableNamesAsync(connectionString));
        }
        finally
        {
            await cleanup();
        }
    }
}
