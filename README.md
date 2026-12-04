# AcutStudio

![.NET CI](https://github.com/ACUT-Studio/project/actions/workflows/ci.yml/badge.svg)


Настільна гра для Windows: **симулятор розвитку міста** + **покрокові бої**.
Командний проєкт з дисципліни «Програмна інженерія. Частина 1».

Документація: [Docs](Docs): [вимоги](Docs/Requirements_Document.md), [архітектура](Docs/Architecture.md), [завдання етапів 5-6](Docs/Tasks_Stage5-6.md).

## Технології

C#, .NET 10, WPF (MVVM), SQLite (`Microsoft.Data.Sqlite`), xUnit.

## Структура

| Проєкт | Призначення |
| :--- | :--- |
| `acut` | WPF-застосунок (Views, ViewModels) |
| `Acut.Core` | Ігрова логіка |
| `Acut.Data` | SQLite: схема, каталог, репозиторії |
| `Acut.Tests` | Тести (xUnit) |

## Запуск

Потрібні Windows і [.NET 10 SDK](https://dotnet.microsoft.com/download).

```powershell
dotnet build acut.slnx
dotnet run --project acut
dotnet test acut.slnx
```

Збереження зберігаються в `%LocalAppData%\AcutStudio\acut.db` (створюється автоматично; щоб почати з нуля, видаліть файл).

## Локальна конфігурація та безпека

Гра працює без паролів, API-ключів і зовнішнього сервера.
[`acut/appsettings.example.json`](acut/appsettings.example.json) — порожній шаблон без секретів,
доданий за вимогою issue #72. Застосунок наразі не читає JSON-конфігурацію; копіювати шаблон
для запуску не потрібно. `appsettings.local.json` і варіанти `.env` виключено з Git.
Якщо з'явиться інтеграція з обліковими даними, передавайте їх через змінні середовища або сховище
секретів ОС; не додавайте значення до коду, прикладів, Git чи повідомлень журналу.

Журнали File і Debug використовують стандартне форматування Serilog і містять діагностичні
параметри та повні винятки. У поточній грі немає паролів чи токенів, тому автоматичного
приховування секретів не додано.
Результати аудиту, обмеження захисту локальних збережень і команди повторної перевірки —
у [`Docs/Security.md`](Docs/Security.md).
