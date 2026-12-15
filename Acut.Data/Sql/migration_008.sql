-- Версія 8: очки характеристик персонажа (Player.StatPoints: 1 рівень = +1 очко, прокачка АТК/ЗАХ = +3).
-- Стовпець StatPoints і початкове нарахування за здобуті рівні (MAX(0, Level - 1)) виконується ідемпотентно в DatabaseInitializer.EnsurePlayerStatPointsColumn.
SELECT 1;
