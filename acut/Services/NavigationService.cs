using Acut.Core.Services;
using acut.ViewModels;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace acut.Services;

/// <summary>Перемикає екрани. Попередній ViewModel звільняється (таймери міста тощо).</summary>
public sealed class NavigationService : ViewModelBase
{
    private readonly IServiceProvider _services;
    private readonly ILogger<NavigationService> _logger;
    private ViewModelBase? _current;

    public NavigationService(IServiceProvider services, ILogger<NavigationService>? logger = null)
    {
        _services = services;
        _logger = logger ?? NullLogger<NavigationService>.Instance;
    }

    public ViewModelBase? CurrentViewModel
    {
        get => _current;
        private set => SetProperty(ref _current, value);
    }

    public Type? PreviousViewModelType { get; private set; }

    public void NavigateTo<TViewModel>() where TViewModel : ViewModelBase
    {
        var previous = _current;
        PreviousViewModelType = previous?.GetType();
        _logger.LogDebug(
            "Navigating from {FromView} to {ToView}",
            previous?.GetType().Name ?? "None", typeof(TViewModel).Name);
        CurrentViewModel = _services.GetRequiredService<TViewModel>();
        (previous as IDisposable)?.Dispose();
    }

    /// <summary>Відповідність стану гри екрану. Пауза відображається поверх міста.</summary>
    public void NavigateTo(GameState state)
    {
        switch (state)
        {
            case GameState.MainMenu: NavigateTo<MainMenuViewModel>(); break;
            case GameState.CharacterCreation: NavigateTo<CharacterCreationViewModel>(); break;
            case GameState.City: NavigateTo<CityViewModel>(); break;
            case GameState.Battle: NavigateTo<BattleViewModel>(); break;
            case GameState.Victory:
            case GameState.Defeat: NavigateTo<VictoryViewModel>(); break;
            case GameState.Paused: NavigateTo<CityViewModel>(); break;
            default:
                _logger.LogError("Unsupported navigation target game state {GameState}", state);
                throw new ArgumentOutOfRangeException(nameof(state), state, null);
        }
    }
}
