using System.Diagnostics;
using Acut.Data.Sqlite;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Acut.Data;

/// <summary>
/// Створює схему та наповнює каталог при першому запуску, застосовує міграції.
/// Версія схеми зберігається в PRAGMA user_version.
/// </summary>
public sealed class DatabaseInitializer
{
    /// <summary>Поточна версія схеми. Нова версія N додає файл Sql/migration_00N.sql.</summary>
    public const int CurrentSchemaVersion = 8;

    private readonly SqliteConnectionFactory _factory;
    private readonly ILogger<DatabaseInitializer> _logger;

    public DatabaseInitializer(SqliteConnectionFactory factory, ILogger<DatabaseInitializer>? logger = null)
    {
        _factory = factory ?? throw new ArgumentNullException(nameof(factory));
        _logger = logger ?? NullLogger<DatabaseInitializer>.Instance;
    }

    public void Initialize()
    {
        using var connection = _factory.CreateConnection();
        var initialVersion = GetUserVersion(connection);
        var version = initialVersion;

        if (version > CurrentSchemaVersion)
        {
            _logger.LogError(
                "Database schema version {ActualVersion} is newer than supported version {SupportedVersion} at {DatabasePath}",
                version, CurrentSchemaVersion, _factory.DatabasePath);
            throw new InvalidOperationException(
                $"Файл БД створено новішою версією гри (схема {version}, підтримується {CurrentSchemaVersion}).");
        }

        if (version == CurrentSchemaVersion)
        {
            _logger.LogDebug(
                "Database schema is up to date (version {SchemaVersion}) at {DatabasePath}",
                version, _factory.DatabasePath);
            return;
        }

        var stopwatch = Stopwatch.StartNew();
        var isNewDatabase = version == 0;
        if (isNewDatabase)
        {
            _logger.LogInformation(
                "Initializing new database at {DatabasePath} (target schema version {TargetVersion})",
                _factory.DatabasePath, CurrentSchemaVersion);
        }
        else
        {
            _logger.LogInformation(
                "Migrating database at {DatabasePath} from schema version {FromVersion} to {TargetVersion}",
                _factory.DatabasePath, version, CurrentSchemaVersion);
        }

        // SQLite дозволяє перестворення таблиць з CHECK лише при вимкнених FK поза транзакцією;
        // перед COMMIT перевіряємо цілісність через PRAGMA foreign_key_check.
        SqlHelper.Execute(connection, null, "PRAGMA foreign_keys = OFF;");
        try
        {
            // Усе або нічого: якщо скрипт впаде, транзакція відкотиться разом із версією схеми.
            using var transaction = connection.BeginTransaction();
            try
            {
                if (isNewDatabase)
                {
                    _logger.LogDebug("Applying base schema script {ScriptName}", "schema.sql");
                    Execute(connection, transaction, ReadResource("schema.sql"));
                    version = 1;
                }
                for (var next = version + 1; next <= CurrentSchemaVersion; next++)
                {
                    if (isNewDatabase && next == 6)
                    {
                        _logger.LogDebug("Applying catalog seed script {ScriptName}", "seed.sql");
                        Execute(connection, transaction, ReadResource("seed.sql"));
                    }

                    if (next == 6)
                        EnsureBattleBuffColumns(connection, transaction);
                    if (next == 7)
                        EnsureEnemyLevelColumn(connection, transaction);
                    if (next == 8)
                        EnsurePlayerStatPointsColumn(connection, transaction);

                    var scriptName = $"migration_{next:D3}.sql";
                    _logger.LogDebug("Applying migration script {ScriptName}", scriptName);
                    Execute(connection, transaction, ReadResource(scriptName));
                }

                if (isNewDatabase && CurrentSchemaVersion < 6)
                {
                    _logger.LogDebug("Applying catalog seed script {ScriptName}", "seed.sql");
                    Execute(connection, transaction, ReadResource("seed.sql"));
                }

                if (SqlHelper.Scalar(connection, transaction, "PRAGMA foreign_key_check;") is not null)
                    throw new InvalidOperationException("Міграція порушила цілісність зовнішніх ключів БД.");

                SetUserVersion(connection, transaction, CurrentSchemaVersion);
                transaction.Commit();
                stopwatch.Stop();

                _logger.LogInformation(
                    "Database initialization completed at {DatabasePath} (schema version {SchemaVersion}, elapsed {ElapsedMs} ms)",
                    _factory.DatabasePath, CurrentSchemaVersion, stopwatch.ElapsedMilliseconds);
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Database initialization failed at {DatabasePath} (from version {FromVersion} to {TargetVersion}); transaction rolled back",
                    _factory.DatabasePath, initialVersion, CurrentSchemaVersion);
                throw;
            }
        }
        finally
        {
            SqlHelper.Execute(connection, null, "PRAGMA foreign_keys = ON;");
        }
    }

    private void EnsureBattleBuffColumns(SqliteConnection connection, SqliteTransaction transaction)
    {
        var columns = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        using (var cmd = SqlHelper.CreateCommand(connection, transaction, "PRAGMA table_info(ActiveBattle);"))
        using (var reader = cmd.ExecuteReader())
        {
            while (reader.Read())
                columns.Add(reader.GetString(1));
        }

        if (!columns.Contains("PlayerAttackBonus"))
        {
            _logger.LogDebug("Adding column {ColumnName} to {TableName}", "PlayerAttackBonus", "ActiveBattle");
            Execute(connection, transaction, "ALTER TABLE ActiveBattle ADD COLUMN PlayerAttackBonus INTEGER NOT NULL DEFAULT 0 CHECK (PlayerAttackBonus >= 0);");
        }
        if (!columns.Contains("PlayerDefenseBonus"))
        {
            _logger.LogDebug("Adding column {ColumnName} to {TableName}", "PlayerDefenseBonus", "ActiveBattle");
            Execute(connection, transaction, "ALTER TABLE ActiveBattle ADD COLUMN PlayerDefenseBonus INTEGER NOT NULL DEFAULT 0 CHECK (PlayerDefenseBonus >= 0);");
        }
    }

    private void EnsureEnemyLevelColumn(SqliteConnection connection, SqliteTransaction transaction)
    {
        var columns = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        using (var cmd = SqlHelper.CreateCommand(connection, transaction, "PRAGMA table_info(EnemyDefinition);"))
        using (var reader = cmd.ExecuteReader())
        {
            while (reader.Read())
                columns.Add(reader.GetString(1));
        }

        if (!columns.Contains("Level"))
        {
            _logger.LogDebug("Adding column {ColumnName} to {TableName}", "Level", "EnemyDefinition");
            Execute(connection, transaction, "ALTER TABLE EnemyDefinition ADD COLUMN Level INTEGER NOT NULL DEFAULT 1 CHECK (Level >= 1);");
        }
    }

    private void EnsurePlayerStatPointsColumn(SqliteConnection connection, SqliteTransaction transaction)
    {
        var columns = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        using (var cmd = SqlHelper.CreateCommand(connection, transaction, "PRAGMA table_info(Player);"))
        using (var reader = cmd.ExecuteReader())
        {
            while (reader.Read())
                columns.Add(reader.GetString(1));
        }

        if (!columns.Contains("StatPoints"))
        {
            _logger.LogDebug("Adding column {ColumnName} to {TableName}", "StatPoints", "Player");
            Execute(connection, transaction, "ALTER TABLE Player ADD COLUMN StatPoints INTEGER NOT NULL DEFAULT 0 CHECK (StatPoints >= 0);");
            Execute(connection, transaction, "UPDATE Player SET StatPoints = MAX(0, Level - 1);");
        }
    }

    private static int GetUserVersion(SqliteConnection connection)
    {
        var result = SqlHelper.Scalar(connection, null, "PRAGMA user_version;");
        return Convert.ToInt32(result);
    }

    // PRAGMA не приймає параметрів; підставляється лише ціле число з константи.
    private static void SetUserVersion(SqliteConnection connection, SqliteTransaction transaction, int version) =>
        SqlHelper.Execute(connection, transaction, $"PRAGMA user_version = {version};");

    private static void Execute(SqliteConnection connection, SqliteTransaction transaction, string script) =>
        SqlHelper.Execute(connection, transaction, script);

    private static string ReadResource(string name)
    {
        using var stream = typeof(DatabaseInitializer).Assembly.GetManifestResourceStream(name)
            ?? throw new InvalidOperationException($"Вбудований SQL-ресурс «{name}» не знайдено.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
