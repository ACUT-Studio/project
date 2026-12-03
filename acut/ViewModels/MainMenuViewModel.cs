using System.Windows;
using Acut.Core.Services;
using acut.Services;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace acut.ViewModels;

public sealed class MainMenuViewModel : ViewModelBase
{
    private readonly NavigationService _navigation;
    private readonly SaveManager _saves;
    private readonly DialogService _dialogs;
    private readonly ILogger<MainMenuViewModel> _logger;

    public MainMenuViewModel(
        NavigationService navigation,
        SaveManager saves,
        DialogService dialogs,
        ILogger<MainMenuViewModel>? logger = null)
    {
        _navigation = navigation;
        _saves = saves;
        _dialogs = dialogs;
        _logger = logger ?? NullLogger<MainMenuViewModel>.Instance;

        NewGameCommand = new RelayCommand(() => _navigation.NavigateTo<CharacterCreationViewModel>());
        ContinueCommand = new RelayCommand(Continue, () => CanContinue);
        SettingsCommand = new RelayCommand(() => _navigation.NavigateTo<SettingsViewModel>());
        ExitCommand = new RelayCommand(() => Application.Current.Shutdown());
    }

    public bool CanContinue => _saves.ListSaves().Count > 0;

    public RelayCommand NewGameCommand { get; }
    public RelayCommand ContinueCommand { get; }
    public RelayCommand SettingsCommand { get; }
    public RelayCommand ExitCommand { get; }

    private void Continue()
    {
        try
        {
            var latest = _saves.ListSaves().FirstOrDefault();
            if (latest is null) return;

            var session = _saves.LoadGame(latest.SaveId);
            if (session is null)
            {
                _logger.LogWarning("Latest save {SaveId} could not be loaded (not found)", latest.SaveId);
                _dialogs.ShowError("Збереження не знайдено.");
                return;
            }
            if (session.CurrentState == GameState.Paused)
                session.ChangeState(GameState.City);
            _navigation.NavigateTo(session.CurrentState);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to continue game from latest save");
            _dialogs.ShowError($"Не вдалося завантажити збереження:\n{ex.Message}");
        }
    }
}
