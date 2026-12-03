using Acut.Core.Domain;
using Acut.Core.Domain.Characters;
using Acut.Core.Services;
using Xunit;

namespace Acut.Tests.Core;

public sealed class InputValidationTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("Герой\n")]
    [InlineData("Ге\0рой")]
    [InlineData("Ге\tрой")]
    public void NewGame_RejectsInvalidName(string? name)
    {
        Assert.NotNull(GameSession.GetPlayerNameError(name));
        Assert.Throws<GameRuleException>(() => GameSession.StartNewGame(name!, null, new FakeCatalog()));
    }

    [Fact]
    public void PlayerConstructor_EnforcesNameLengthOutsideNewGame()
    {
        Assert.Throws<ArgumentException>(() => new Player(new string('а', 25), AppearanceSettings.Default));
        Assert.Equal(new string('а', 24), new Player(new string('а', 24), AppearanceSettings.Default).Name);
    }

    [Theory]
    [InlineData(null, "Light", "Traveler")]
    [InlineData("Unknown", "Light", "Traveler")]
    [InlineData("Short", "", "Traveler")]
    [InlineData("Short", "Light", "Unknown")]
    public void Appearance_IsValidatedByCore(string? hair, string skin, string outfit)
    {
        var appearance = new AppearanceSettings(hair!, skin, outfit);
        Assert.NotNull(appearance.GetValidationError());
        Assert.Throws<ArgumentException>(() => new Player("Герой", appearance));
        Assert.Throws<GameRuleException>(() => GameSession.StartNewGame("Герой", appearance, new FakeCatalog()));
    }

    [Fact]
    public void Session_RejectsUnknownStateAndNegativeElapsedTime()
    {
        var session = GameSession.StartNewGame("Герой", null, new FakeCatalog());
        Assert.Throws<ArgumentOutOfRangeException>(() => new GameSession(Guid.NewGuid(), DateTime.UtcNow,
            (GameState)999, session.Player, session.City, session.Dispatcher));
        Assert.Throws<ArgumentException>(() => new GameSession(Guid.Empty, DateTime.UtcNow,
            GameState.City, session.Player, session.City, session.Dispatcher));
        Assert.Throws<ArgumentOutOfRangeException>(() => session.Tick(TimeSpan.FromSeconds(-1)));
        Assert.Equal(TimeSpan.Zero, session.Player.Statistics.PlayTime);
    }
}
