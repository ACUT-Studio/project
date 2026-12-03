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
    public const int CurrentSchemaVersion = 5;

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
                var scriptName = $"migration_{next:D3}.sql";
                _logger.LogDebug("Applying migration script {ScriptName}", scriptName);
                Execute(connection, transaction, ReadResource(scriptName));
            }

            if (isNewDatabase)
            {
                _logger.LogDebug("Applying catalog seed script {ScriptName}", "seed.sql");
                Execute(connection, transaction, ReadResource("seed.sql"));
            }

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
