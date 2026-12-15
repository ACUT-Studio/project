using System.Globalization;
using System.Windows;
using System.Windows.Data;
using Acut.Core.Domain.Progress;

namespace acut.Converters;

/// <summary>Повертає піксельну іконку для навички в дереві розвитку.</summary>
public sealed class SkillIconConverter : IValueConverter
{
    public object? Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        var (id, name) = value switch
        {
            Skill skill => (skill.Id, skill.Name.Trim().ToLowerInvariant()),
            string text => (0, text.Trim().ToLowerInvariant()),
            _ => (0, string.Empty)
        };

        string key = id switch
        {
            1 => "BuildingTexture2",
            2 => "BuildingTexture5",
            3 => "BuildingTexture6",
            _ => name switch
            {
                var s when s.Contains("будів") => "BuildingTexture2",
                var s when s.Contains("ремесл") || s.Contains("зілл") => "BuildingTexture5",
                var s when s.Contains("торгів") || s.Contains("рин") => "BuildingTexture6",
                _ => "ProgressBookIcon"
            }
        };

        return Application.Current?.TryFindResource(key)
               ?? Application.Current?.TryFindResource("ProgressBookIcon");
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotSupportedException();
}
