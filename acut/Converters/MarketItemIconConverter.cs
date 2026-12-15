using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media.Imaging;

namespace acut.Converters;

public class MarketItemIconConverter : IValueConverter
{
    private static BitmapImage? _marketSheet;
    private static bool _marketSheetTried;
    private static BitmapImage? _alchemySheet;
    private static bool _alchemySheetTried;
    private static BitmapImage? _gearSheet;
    private static bool _gearSheetTried;
    private static readonly Dictionary<string, CroppedBitmap> _cache = new();

    public object? Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        var name = value?.ToString()?.Trim().ToLowerInvariant() ?? "";

        // 1. Нові зілля бафів та алхімічні інгредієнти (alchemy-items-sheet.png, 7 слотів по 96x96)
        int? alchemySlot = name switch
        {
            var s when s.Contains("люті") => 0,
            var s when s.Contains("кам'яної шкіри") || s.Contains("кам’яної шкіри") => 1,
            var s when s.Contains("трава") => 2,
            var s when s.Contains("слиз") => 3,
            var s when s.Contains("ікло") => 4,
            var s when s.Contains("уламок") => 5,
            var s when s.Contains("корінь") => 6,
            _ => null
        };

        if (alchemySlot is int slot)
        {
            var cacheKey = $"alchemy:{slot}";
            if (_cache.TryGetValue(cacheKey, out var cached))
                return cached;

            var sheet = GetAlchemySheet();
            if (sheet is not null)
            {
                const int tileCount = 7;
                int tileW = sheet.PixelWidth / tileCount;
                int tileH = sheet.PixelHeight;
                var cropped = new CroppedBitmap(sheet, new Int32Rect(slot * tileW, 0, tileW, tileH));
                _cache[cacheKey] = cropped;
                return cropped;
            }
        }

        // 2. Високорівневе спорядження (gear-items-sheet.png, 4 слоти по 96x96)
        int? gearSlot = name switch
        {
            var s when s.Contains("міфриловий меч") => 0,
            var s when s.Contains("обсидіановий клинок") => 1,
            var s when s.Contains("лицарські лати") => 2,
            var s when s.Contains("обсидіанова броня") => 3,
            _ => null
        };

        if (gearSlot is int gSlot)
        {
            var cacheKey = $"gear:{gSlot}";
            if (_cache.TryGetValue(cacheKey, out var cached))
                return cached;

            var sheet = GetGearSheet();
            if (sheet is not null)
            {
                const int tileCount = 4;
                int tileW = sheet.PixelWidth / tileCount;
                int tileH = sheet.PixelHeight;
                var cropped = new CroppedBitmap(sheet, new Int32Rect(gSlot * tileW, 0, tileW, tileH));
                _cache[cacheKey] = cropped;
                return cropped;
            }
        }

        // 3. Зілля лікування та базове спорядження зі спрайт-шита ринку (market-items-sheet.png)
        (double x, double y, double w, double h)? rect = name switch
        {
            var s when s.Contains("мале зілля") => (0.12, 0.20, 0.16, 0.28),
            var s when s.Contains("середнє зілля") => (0.30, 0.20, 0.18, 0.28),
            var s when s.Contains("велике зілля") || s.Contains("еліксир") => (0.51, 0.19, 0.15, 0.30),
            var s when s.Contains("залізний меч") => (0.68, 0.20, 0.22, 0.29),
            var s when s.Contains("сталевий меч") => (0.16, 0.52, 0.22, 0.30),
            var s when s.Contains("шкіряна броня") => (0.40, 0.52, 0.19, 0.30),
            var s when s.Contains("залізна броня") => (0.61, 0.52, 0.23, 0.30),
            _ => null
        };

        if (rect is { } r)
        {
            var cacheKey = $"market:{r.x}:{r.y}";
            if (_cache.TryGetValue(cacheKey, out var cached))
                return cached;

            var sheet = GetMarketSheet();
            if (sheet is not null)
            {
                int px = (int)(sheet.PixelWidth * r.x);
                int py = (int)(sheet.PixelHeight * r.y);
                int pw = Math.Min((int)(sheet.PixelWidth * r.w), sheet.PixelWidth - px);
                int ph = Math.Min((int)(sheet.PixelHeight * r.h), sheet.PixelHeight - py);

                var cropped = new CroppedBitmap(sheet, new Int32Rect(px, py, pw, ph));
                _cache[cacheKey] = cropped;
                return cropped;
            }
        }

        // Запасні іконки
        string resourceKey = name switch
        {
            var s when s.Contains("зілля") || s.Contains("еліксир") => "PotionIcon",
            var s when s.Contains("меч") || s.Contains("клинок") => "InventoryWeaponIcon",
            var s when s.Contains("броня") || s.Contains("лати") => "InventoryArmorIcon",
            _ => "InventoryIcon"
        };

        return Application.Current?.TryFindResource(resourceKey)
               ?? Application.Current?.TryFindResource("InventoryIcon");
    }

    private static BitmapImage? GetMarketSheet()
    {
        if (_marketSheetTried) return _marketSheet;
        _marketSheetTried = true;
        try
        {
            _marketSheet = new BitmapImage(new Uri(
                "pack://application:,,,/acut;component/Assets/Items/market-items-sheet.png",
                UriKind.Absolute));
        }
        catch { _marketSheet = null; }
        return _marketSheet;
    }

    private static BitmapImage? GetAlchemySheet()
    {
        if (_alchemySheetTried) return _alchemySheet;
        _alchemySheetTried = true;
        try
        {
            _alchemySheet = new BitmapImage(new Uri(
                "pack://application:,,,/acut;component/Assets/Items/alchemy-items-sheet.png",
                UriKind.Absolute));
        }
        catch { _alchemySheet = null; }
        return _alchemySheet;
    }

    private static BitmapImage? GetGearSheet()
    {
        if (_gearSheetTried) return _gearSheet;
        _gearSheetTried = true;
        try
        {
            _gearSheet = new BitmapImage(new Uri(
                "pack://application:,,,/acut;component/Assets/Items/gear-items-sheet.png",
                UriKind.Absolute));
        }
        catch { _gearSheet = null; }
        return _gearSheet;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotSupportedException();
}
