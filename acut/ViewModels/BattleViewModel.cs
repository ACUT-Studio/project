using System.Collections.ObjectModel;
using System.Windows.Input;
using Acut.Core.Domain.Combat;
using Acut.Core.Domain.Characters;
using Acut.Core.Domain.Items;
using Acut.Core.Services;
using acut.Services;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace acut.ViewModels;

/// <summary>Відображає поточний бій і передає всі правила доменній моделі.</summary>
public sealed class BattleViewModel : ViewModelBase
{
    private readonly GameSession _session;
    private readonly NavigationService _navigation;
    private readonly SettingsService? _settings;
    private readonly ILogger<BattleViewModel> _logger;
    private ItemStack? _selectedItem;
    private string _statusMessage = string.Empty;

    public BattleViewModel(
        NavigationService navigation,
        SaveManager saves,
        ILogger<BattleViewModel>? logger = null,
        SettingsService? settings = null)
    {
        _navigation = navigation;
        _settings = settings;
        _logger = logger ?? NullLogger<BattleViewModel>.Instance;
        _session = saves.Current ?? throw new InvalidOperationException("Гру не розпочато.");
        Battle = _session.ActiveBattle ?? throw new InvalidOperationException("Активного бою немає.");
        AttackCommand = ActionCommand(BattleAction.Attack);
        DefendCommand = ActionCommand(BattleAction.Defend);
        UseItemCommand = ActionCommand(BattleAction.UseItem);
        ContinueCommand = new RelayCommand(Finish, () => Battle.State == BattleState.Finished);
        Refresh();
        // Збереження може припадати на початок ходу ворога.
        if (Battle.State == BattleState.EnemyTurn) ResolveEnemy();
    }

    public Battle Battle { get; }
    public bool EnableBattleAnimations => _settings?.Current.EnableBattleAnimations ?? true;
    public string PlayerName => Battle.Player.Name;
    public AppearanceSettings Appearance => Battle.Player.Appearance;
    public string EnemyName => Battle.Enemy.Name;
    public int PlayerHealth => Battle.Player.Health;
    public int PlayerMaxHealth => Battle.Player.MaxHealth;
    public int EnemyHealth => Battle.Enemy.Health;
    public int EnemyMaxHealth => Battle.Enemy.MaxHealth;
    public int EnemyLevel => Battle.Enemy.Level;
    public int EnemyAttack => Battle.Enemy.AttackPower;
    public int EnemyDefense => Battle.Enemy.Defense;
    public int PlayerLevel => Battle.Player.Level;
    public int PlayerTotalAttack => Battle.Player.TotalAttackPower + Battle.PlayerAttackBonus;
    public int PlayerTotalDefense => Battle.Player.TotalDefense + Battle.PlayerDefenseBonus;
    public int PlayerAttackBonus => Battle.PlayerAttackBonus;
    public int PlayerDefenseBonus => Battle.PlayerDefenseBonus;
    public string ActiveBuffsText
    {
        get
        {
            var parts = new List<string>();
            if (Battle.PlayerAttackBonus > 0) parts.Add($"АТК +{Battle.PlayerAttackBonus}");
            if (Battle.PlayerDefenseBonus > 0) parts.Add($"ЗАХ +{Battle.PlayerDefenseBonus}");
            return parts.Count == 0 ? string.Empty : $"Активні бафи: {string.Join(" · ", parts)}";
        }
    }
    public string TurnText => Battle.State == BattleState.Finished ? "Бій завершено" : $"Хід {Battle.TurnNumber} · ваш вибір";
    public ObservableCollection<string> Log { get; } = new();
    public ObservableCollection<ItemStack> Items { get; } = new();
    public ItemStack? SelectedItem
    {
        get => _selectedItem;
        set { if (SetProperty(ref _selectedItem, value)) CommandManager.InvalidateRequerySuggested(); }
    }
    public string StatusMessage { get => _statusMessage; private set => SetProperty(ref _statusMessage, value); }
    public RelayCommand AttackCommand { get; }
    public RelayCommand DefendCommand { get; }
    public RelayCommand UseItemCommand { get; }
    public RelayCommand ContinueCommand { get; }

    private RelayCommand ActionCommand(BattleAction action) => new(() => Act(action),
        () => _session.CurrentState == GameState.Battle && Battle.CanExecutePlayerAction(action, SelectedItem?.Item));

    private void Act(BattleAction action)
    {
        if (!Battle.CanExecutePlayerAction(action, SelectedItem?.Item) || _session.CurrentState != GameState.Battle) return;
        var turn = Battle.TurnNumber;
        var result = Battle.ExecutePlayerAction(action, SelectedItem?.Item);
        _logger.LogDebug(
            "Battle turn {Turn}: player executed {Action} (Damage: {Damage}, Healed: {Healed}, AttackBonus: {AttackBonus}, DefenseBonus: {DefenseBonus}, EnemyHP: {EnemyHealth}/{EnemyMaxHealth})",
            turn, action, result.Damage, result.HealedAmount, Battle.PlayerAttackBonus, Battle.PlayerDefenseBonus, Battle.Enemy.Health, Battle.Enemy.MaxHealth);
        Log.Insert(0, $"Хід {turn} · {result.Message}");
        ResolveEnemy();
        if (Battle.State == BattleState.Finished) Finish();
    }

    private void ResolveEnemy()
    {
        if (Battle.State == BattleState.EnemyTurn)
        {
            var turn = Battle.TurnNumber;
            var result = Battle.ExecuteEnemyAction();
            _logger.LogDebug(
                "Battle turn {Turn}: enemy {EnemyName} executed {Action} (Damage: {Damage}, PlayerHP: {PlayerHealth}/{PlayerMaxHealth})",
                turn, Battle.Enemy.Name, result.Action, result.Damage, Battle.Player.Health, Battle.Player.MaxHealth);
            Log.Insert(0, $"Хід {turn} · {result.Message}");
        }
        Refresh();
    }

    private void Finish()
    {
        try
        {
            _session.FinishBattle();
            _navigation.NavigateTo(_session.CurrentState);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to finish and save battle in session {SessionId}", _session.SessionId);
            StatusMessage = $"Не вдалося зберегти результат: {ErrorMessages.Describe(ex)} Натисніть «Результат», щоб повторити.";
            Refresh();
        }
    }

    private void Refresh()
    {
        var selectedId = SelectedItem?.Item.Id;
        Items.Clear();
        foreach (var stack in Battle.Player.Inventory.GetItems().Where(s => s.Item is Potion)) Items.Add(stack);
        SelectedItem = Items.FirstOrDefault(s => s.Item.Id == selectedId) ?? Items.FirstOrDefault();
        foreach (var name in new[] { nameof(PlayerHealth), nameof(PlayerMaxHealth), nameof(EnemyHealth), nameof(EnemyMaxHealth), nameof(TurnText), nameof(PlayerAttackBonus), nameof(PlayerDefenseBonus), nameof(PlayerTotalAttack), nameof(PlayerTotalDefense), nameof(ActiveBuffsText) })
            OnPropertyChanged(name);
        CommandManager.InvalidateRequerySuggested();
    }
}
