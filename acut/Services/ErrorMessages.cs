using System.Data.Common;
using System.IO;
using Acut.Core.Domain;

namespace acut.Services;

/// <summary>Безпечні повідомлення для користувача; технічні подробиці залишаються в журналі.</summary>
public static class ErrorMessages
{
    public static bool IsRecoverable(Exception error) => error is
        DbException or InvalidDataException or IOException or UnauthorizedAccessException or GameRuleException;

    public static string Describe(Exception error) => error switch
    {
        GameRuleException rule => rule.Message,
        InvalidDataException => "Збереження пошкоджене або несумісне з цією версією гри. Спробуйте інше збереження.",
        FileNotFoundException or DirectoryNotFoundException => "Файл збереження не знайдено. Перевірте, чи його не перемістили.",
        UnauthorizedAccessException => "Немає доступу до файлів гри. Перевірте права доступу до папки AcutStudio.",
        DbException => "База даних недоступна або пошкоджена. Закрийте інші копії гри та спробуйте ще раз.",
        IOException => "Не вдалося прочитати або записати файли гри. Перевірте вільне місце й доступність диска.",
        _ => "Сталася непередбачена помилка. Подробиці записано в журнал."
    };
}
