using Acut.Core.Services;
using Xunit;

namespace Acut.Tests.Data;

public sealed class SecurityTests
{
    [Theory]
    [InlineData("';DROP TABLE Player;--")]
    [InlineData("../outside/acut.db")]
    [InlineData("a;Mode=ReadOnly")]
    public void Save_UntrustedNamesRemainData_AndDeletionOnlyAffectsSelectedSave(string name)
    {
        using var db = new TestDatabase();
        var untrusted = GameSession.StartNewGame(name, null, db.Catalog);
        var other = GameSession.StartNewGame("Герой", null, db.Catalog);
        db.Saves.Save(untrusted);
        db.Saves.Save(other);

        Assert.Equal(name, db.Saves.Load(untrusted.SessionId)!.Player.Name);
        Assert.Contains(db.Saves.ListSaves(), save => save.Name.Contains(name));
        Assert.Equal(2, db.Count("Player"));
        db.Saves.Delete(untrusted.SessionId);
        Assert.Null(db.Saves.Load(untrusted.SessionId));
        Assert.NotNull(db.Saves.Load(other.SessionId));
        Assert.Equal(1, db.Count("Player"));
    }
}
