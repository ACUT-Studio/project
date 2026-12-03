using Acut.Core.Services;
using Acut.Data;
using Acut.Data.Sqlite;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Testing;
using Xunit;

namespace Acut.Tests.Data;

public sealed class DataLoggingTests
{
    [Fact]
    public void DatabaseInitializer_NewDatabaseAndSecondCall_LogsInformationThenDebug()
    {
        var options = new SqliteConnectionStringBuilder
        {
            DataSource = $"acut-log-init-{Guid.NewGuid():N}",
            Mode = SqliteOpenMode.Memory,
            Cache = SqliteCacheMode.Shared,
            Pooling = false
        };
        var factory = new SqliteConnectionFactory(options);
        using var keepAlive = factory.CreateConnection();
        var logger = new FakeLogger<DatabaseInitializer>();
        var initializer = new DatabaseInitializer(factory, logger);

        initializer.Initialize();
        var firstRun = logger.Collector.GetSnapshot();
        Assert.Contains(firstRun, r => r.Level == LogLevel.Information && r.Message.Contains("Initializing new database"));
        Assert.Contains(firstRun, r => r.Level == LogLevel.Information && r.Message.Contains("completed"));

        logger.Collector.Clear();
        initializer.Initialize();
        var secondRun = logger.Collector.GetSnapshot();
        Assert.Single(secondRun, r => r.Level == LogLevel.Debug && r.Message.Contains("up to date"));
    }

    [Fact]
    public void DatabaseInitializer_NewerSchemaVersion_LogsErrorAndThrows()
    {
        using var db = new TestDatabase();
        db.Execute($"PRAGMA user_version = {DatabaseInitializer.CurrentSchemaVersion + 1};");

        var logger = new FakeLogger<DatabaseInitializer>();
        var initializer = new DatabaseInitializer(db.Factory, logger);

        Assert.Throws<InvalidOperationException>(() => initializer.Initialize());

        Assert.Single(logger.Collector.GetSnapshot(), r =>
            r.Level == LogLevel.Error && r.Message.Contains("newer than supported"));
    }

    [Fact]
    public void SqliteSaveRepository_SaveLoadMissingAndDelete_LogsExpectedLevels()
    {
        using var db = new TestDatabase();
        var logger = new FakeLogger<SqliteSaveRepository>();
        var repo = new SqliteSaveRepository(db.Factory, db.Catalog, logger);
        var session = GameSession.StartNewGame("Олена", null, db.Catalog);

        repo.Save(session);
        var loaded = repo.Load(session.SessionId);
        var missing = repo.Load(Guid.NewGuid());
        repo.Delete(session.SessionId);
        repo.Delete(Guid.NewGuid());

        Assert.NotNull(loaded);
        Assert.Null(missing);

        var records = logger.Collector.GetSnapshot();
        Assert.Contains(records, r => r.Level == LogLevel.Debug && r.Message.Contains("Persisted save"));
        Assert.Contains(records, r => r.Level == LogLevel.Debug && r.Message.Contains("Loaded save"));
        Assert.Contains(records, r => r.Level == LogLevel.Warning && r.Message.Contains("not found"));
        Assert.Contains(records, r => r.Level == LogLevel.Debug && r.Message.Contains("Deleted save"));
        Assert.Contains(records, r => r.Level == LogLevel.Warning && r.Message.Contains("no matching record existed"));
    }

    [Fact]
    public void SqliteSaveRepository_CorruptedSaveWithoutPlayer_LogsErrorAndThrows()
    {
        using var db = new TestDatabase();
        var logger = new FakeLogger<SqliteSaveRepository>();
        var repo = new SqliteSaveRepository(db.Factory, db.Catalog, logger);
        var saveId = Guid.NewGuid();

        db.Execute($"""
            INSERT INTO GameSave (SaveId, Name, CreatedAt, UpdatedAt, CurrentState)
            VALUES ('{saveId}', 'Пошкоджене', '2026-01-01T00:00:00.0000000Z', '2026-01-01T00:00:00.0000000Z', 'City');
            """);

        Assert.Throws<InvalidDataException>(() => repo.Load(saveId));

        Assert.Single(logger.Collector.GetSnapshot(), r =>
            r.Level == LogLevel.Error && r.Message.Contains("missing Player record"));
    }
}

