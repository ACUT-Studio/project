using Acut.Core.Services;
using Microsoft.Data.Sqlite;
using Xunit;

namespace Acut.Tests.Data;

public sealed class CorruptSaveTests
{
    [Theory]
    [InlineData("999")]
    [InlineData("Unknown")]
    [InlineData("MainMenu")]
    [InlineData("Battle")]
    [InlineData("Victory")]
    public void Load_RejectsInvalidOrInconsistentState_AndKeepsCurrentSession(string state)
    {
        using var db = new TestDatabase();
        var session = GameSession.StartNewGame("Герой", null, db.Catalog);
        var manager = new SaveManager(db.Saves);
        manager.Register(session);
        session.Save();
        db.Execute("PRAGMA ignore_check_constraints = ON;");
        using var command = db.Connection.CreateCommand();
        command.CommandText = "UPDATE GameSave SET CurrentState = $state";
        command.Parameters.AddWithValue("$state", state);
        command.ExecuteNonQuery();

        Assert.Throws<InvalidDataException>(() => manager.LoadGame(session.SessionId));
        Assert.Same(session, manager.Current);
    }

    [Theory]
    [InlineData("UPDATE GameSave SET CreatedAt = 'invalid-date'")]
    [InlineData("UPDATE Player SET HairStyle = 'Unknown'")]
    public void Load_WrapsMalformedDataWithOriginalException(string sql)
    {
        using var db = new TestDatabase();
        var session = GameSession.StartNewGame("Герой", null, db.Catalog);
        db.Saves.Save(session);
        db.Execute(sql);
        var error = Assert.Throws<InvalidDataException>(() => db.Saves.Load(session.SessionId));
        Assert.NotNull(error.InnerException);
    }

    [Fact]
    public void PlayerName_WithSqlSyntax_RoundtripsAsData()
    {
        using var db = new TestDatabase();
        var session = GameSession.StartNewGame("O'Brien';--", null, db.Catalog);
        db.Saves.Save(session);
        Assert.Equal(session.Player.Name, db.Saves.Load(session.SessionId)!.Player.Name);
        Assert.Equal(1, db.Count("GameSave"));
    }

    [Fact]
    public void MissingSchema_ReportsSqliteException()
    {
        using var db = new TestDatabase();
        db.Execute("DROP TABLE PlayerStatistics;");
        var session = GameSession.StartNewGame("Герой", null, db.Catalog);
        Assert.Throws<SqliteException>(() => db.Saves.Save(session));
        Assert.Equal(0, db.Count("GameSave"));
    }
}
