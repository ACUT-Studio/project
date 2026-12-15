using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media.Imaging;

namespace acut.Converters;

public class EnemyPortraitConverter : IValueConverter
{
    public object? Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        var key = value?.ToString()?.Trim().ToLowerInvariant() ?? "";

        if (key is "слизь" or "slime")
        {
            var single = TryLoad("slime1.png");
            if (single is not null)
                return single;

            return TryLoadFirstFrame("Sprite-0001-sheet.png", 3);
        }

        var fileName = key switch
        {
            "гоблін" or "goblin" => "goblin.png",
            "вовк" or "wolf" => "wolf.png",
            "бандит" or "bandit" => "Bandit.png",
            "ватажок розбійників" or "boss" => "LeaderoftheBandits.png",
            "скелет-воїн" or "skeleton" => "SkeletonWarrior.png",
            "орк-берсерк" or "orc" => "OrcBerserker.png",
            "темний лицар" or "dark knight" => "DarkKnight.png",
            "кам'яний голем" or "кам’яний голем" or "golem" => "StoneGolem.png",
            "володар попелу" or "ash lord" => "AshLord.png",
            _ => "goblin.png"
        };

        return TryLoad(fileName);
    }

    private static BitmapImage? TryLoad(string fileName)
    {
        try
        {
            var uri = new Uri($"pack://application:,,,/acut;component/Assets/Enemies/{fileName}", UriKind.Absolute);
            return new BitmapImage(uri);
        }
        catch
        {
            return null;
        }
    }

    private static CroppedBitmap? TryLoadFirstFrame(string fileName, int frameCount)
    {
        try
        {
            var uri = new Uri($"pack://application:,,,/acut;component/Assets/Enemies/{fileName}", UriKind.Absolute);
            var sheet = new BitmapImage(uri);
            return new CroppedBitmap(sheet, new Int32Rect(0, 0, sheet.PixelWidth / frameCount, sheet.PixelHeight));
        }
        catch
        {
            return null;
        }
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotSupportedException();
}