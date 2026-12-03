namespace Acut.Core.Domain.Characters;

public sealed record AppearanceSettings(string HairStyle, string SkinColor, string Outfit)
{
    public static AppearanceSettings Default { get; } = new("Short", "Light", "Traveler");

    public string? GetValidationError()
    {
        if (HairStyle is not ("Short" or "Long" or "Braid")) return "Оберіть зачіску зі списку.";
        if (SkinColor is not ("Light" or "Tan" or "Dark")) return "Оберіть тон шкіри зі списку.";
        if (Outfit is not ("Traveler" or "Merchant" or "Knight")) return "Оберіть одяг зі списку.";
        return null;
    }
}
