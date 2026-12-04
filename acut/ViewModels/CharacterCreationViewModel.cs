using Acut.Core.Abstractions;
using Acut.Core.Domain;
using Acut.Core.Domain.Characters;
using Acut.Core.Services;
using acut.Services;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace acut.ViewModels;

public sealed record AppearanceOption(string Value, string Label);

public sealed class CharacterCreationViewModel : ViewModelBase
{
    private readonly NavigationService _navigation;
    private readonly SaveManager _saves;
    private readonly ICatalogRepository _catalog;
    private readonly DialogService _dialogs;
    private readonly ILogger<CharacterCreationViewModel> _logger;
    private readonly ILoggerFactory? _loggerFactory;

    private string _name = string.Empty;
    private string _hairStyle = "Short";
    private string _skinColor = "Light";
    private string _outfit = "Traveler";

    public CharacterCreationViewModel(
        NavigationService navigation,
        SaveManager saves,
        ICatalogRepository catalog,
        DialogService dialogs,
        ILogger<CharacterCreationViewModel>? logger = null,
        ILoggerFactory? loggerFactory = null)
    {
        _navigation = navigation;
        _saves = saves;
        _catalog = catalog;
        _dialogs = dialogs;
        _logger = logger ?? NullLogger<CharacterCreationViewModel>.Instance;
        _loggerFactory = loggerFactory;

        ConfirmCommand = new RelayCommand(Confirm, () => NameError is null && AppearanceError is null);
        CancelCommand = new RelayCommand(() => _navigation.NavigateTo<MainMenuViewModel>());
    }

    public AppearanceOption[] HairStyles { get; } =
        [new("Short", "Коротка"), new("Long", "Довга"), new("Braid", "Коса")];
    public AppearanceOption[] SkinColors { get; } =
        [new("Light", "Світлий"), new("Tan", "Засмаглий"), new("Dark", "Темний")];
    public AppearanceOption[] Outfits { get; } =
        [new("Traveler", "Мандрівник"), new("Merchant", "Торговець"), new("Knight", "Лицар")];

    public string Name
    {
        get => _name;
        set
        {
            if (!SetProperty(ref _name, value)) return;
            OnPropertyChanged(nameof(NameError));
            System.Windows.Input.CommandManager.InvalidateRequerySuggested();
        }
    }
    public string? NameError => GameSession.GetPlayerNameError(Name);
    public AppearanceSettings PreviewAppearance => new(HairStyle, SkinColor, Outfit);
    public string? AppearanceError => PreviewAppearance.GetValidationError();

    private void RefreshAppearance()
    {
        OnPropertyChanged(nameof(PreviewAppearance));
        OnPropertyChanged(nameof(AppearanceError));
        System.Windows.Input.CommandManager.InvalidateRequerySuggested();
    }
    public string HairStyle
    {
        get => _hairStyle;
        set { if (SetProperty(ref _hairStyle, value)) RefreshAppearance(); }
    }
    public string SkinColor
    {
        get => _skinColor;
        set { if (SetProperty(ref _skinColor, value)) RefreshAppearance(); }
    }
    public string Outfit
    {
        get => _outfit;
        set { if (SetProperty(ref _outfit, value)) RefreshAppearance(); }
    }

    public RelayCommand ConfirmCommand { get; }
    public RelayCommand CancelCommand { get; }

    private void Confirm()
    {
        if (NameError is not null || AppearanceError is not null) return;
        try
        {
            var dispatcher = new GameEventDispatcher(_loggerFactory?.CreateLogger<GameEventDispatcher>());
            var session = GameSession.StartNewGame(
                Name, PreviewAppearance, _catalog, dispatcher, _loggerFactory?.CreateLogger<GameSession>());
            _saves.Register(session);
            session.Save(); // перше збереження: «Створення персонажа підтверджено»
            _navigation.NavigateTo(session.CurrentState);
        }
        catch (GameRuleException ex)
        {
            _logger.LogWarning("Character creation rejected: {Reason}", ex.Message);
            _dialogs.ShowError(ex.Message);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unexpected error while creating character {PlayerName}", Name);
            _dialogs.ShowError(ErrorMessages.Describe(ex));
        }
    }
}
