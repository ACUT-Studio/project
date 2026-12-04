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
    private bool _canContinue;
    private string _statusMessage = string.Empty;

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
        RefreshSavesCommand = new RelayCommand(RefreshSaves);
        RefreshSaves();
    }

    public bool CanContinue { get => _canContinue; private set => SetProperty(ref _canContinue, value); }
    public string StatusMessage { get => _statusMessage; private set => SetProperty(ref _statusMessage, value); }
    public RelayCommand RefreshSavesCommand { get; }

    private void RefreshSaves()
    {
        try
        {
            CanContinue = _saves.ListSaves().Count > 0;
            StatusMessage = string.Empty;
        }
        catch (Exception ex) when (ErrorMessages.IsRecoverable(ex) || ex is FormatException or ArgumentException)
        {
            _logger.LogError(ex, "Не вдалося прочитати список збережень");
            CanContinue = false;
            StatusMessage = ErrorMessages.Describe(ex);
        }
        System.Windows.Input.CommandManager.InvalidateRequerySuggested();
    }

    public RelayCommand NewGameCommand { get; }
    public RelayCommand ContinueCommand { get; }
    public RelayCommand SettingsCommand { get; }
    public RelayCommand ExitCommand { get; }

    private void Continue()
    {
        try
        {
            var latest = _saves.ListSaves().FirstOrDefault();
            if (latest is null)
            {
                CanContinue = false;
                StatusMessage = "Збереження не знайдено.";
                return;
            }

            var session = _saves.LoadGame(latest.SaveId);
            if (session is null)
            {
                _logger.LogWarning("Latest save {SaveId} could not be loaded (not found)", latest.SaveId);
                StatusMessage = "Збереження не знайдено.";
                return;
            }
            if (session.CurrentState == GameState.Paused)
                session.ChangeState(GameState.City);
            _navigation.NavigateTo(session.CurrentState);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to continue game from latest save");
            StatusMessage = ErrorMessages.Describe(ex);
        }
    }
}
