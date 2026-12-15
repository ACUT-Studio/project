using System.Collections.ObjectModel;
using System.Windows.Input;
using Acut.Core.Domain;
using Acut.Core.Domain.Items;
using Acut.Core.Domain.Characters;
using Acut.Core.Services;
using acut.Services;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace acut.ViewModels;

public sealed record InventorySlot(int Index, ItemStack? Stack, bool IsSelected)
{
    public bool IsOccupied => Stack is not null;
    public string Hint => Stack is null ? "Порожня комірка" : $"{Stack.Item.Name} · кількість: {Stack.Quantity}";
}

/// <summary>Інвентар і спорядження поточної сесії. Місто зупинене, доки відкрито екран.</summary>
public sealed class InventoryViewModel : ViewModelBase
{
    private readonly GameSession _session;
    private readonly NavigationService _navigation;
    private readonly ILogger<InventoryViewModel> _logger;
    private readonly bool _resumeOnBack;
    private string _statusMessage = string.Empty;
    private ItemStack? _selectedItem;

    public InventoryViewModel(
        NavigationService navigation,
        SaveManager saves,
        ILogger<InventoryViewModel>? logger = null)
    {
        _navigation = navigation;
        _logger = logger ?? NullLogger<InventoryViewModel>.Instance;
        _session = saves.Current ?? throw new InvalidOperationException("Гру не розпочато.");
        _resumeOnBack = _session.CurrentState == GameState.City;
        if (_resumeOnBack) _session.ChangeState(GameState.Paused);
        BackCommand = new RelayCommand(Back);
        SelectItemCommand = new RelayCommand(p => SelectItem(p as InventorySlot),
            p => p is InventorySlot { IsOccupied: true });
        EquipCommand = new RelayCommand(p => Equip(p as Item), p => CanEquip(p as Item));
        DeleteItemCommand = new RelayCommand(p => Delete(p as Item, false), p => CanDelete(p as Item));
        DeleteAllItemCommand = new RelayCommand(p => Delete(p as Item, true), p => CanDeleteAll(p as Item));
        UnequipWeaponCommand = new RelayCommand(() => Unequip(true), () => IsCityPaused && EquippedWeapon is not null);
        UnequipArmorCommand = new RelayCommand(() => Unequip(false), () => IsCityPaused && EquippedArmor is not null);
        UpgradeAttackCommand = new RelayCommand(() => UpgradeStat(true), () => IsCityPaused && StatPoints > 0);
        UpgradeDefenseCommand = new RelayCommand(() => UpgradeStat(false), () => IsCityPaused && StatPoints > 0);
        Refresh();
    }

    public ObservableCollection<ItemStack> Items { get; } = new();
    public ObservableCollection<InventorySlot> Slots { get; } = new();
    public ItemStack? SelectedItem => _selectedItem;
    public bool HasSelection => SelectedItem is not null;
    public bool HasMultipleSelected => SelectedItem is { Quantity: > 1 };
    public string DeleteButtonText => HasMultipleSelected ? "Видалити (1)" : "Видалити";
    public bool IsEquipmentSelected => SelectedItem?.Item is Weapon or Armor;
    public bool IsSelectedEquipped => SelectedItem is not null &&
        (SelectedItem.Item.Id == EquippedWeapon?.Id || SelectedItem.Item.Id == EquippedArmor?.Id);
    public string EquipButtonText => IsSelectedEquipped ? "Вдягнуто" : "Вдягнути";
    public string SelectedItemStats => SelectedItem?.Item switch
    {
        Weapon weapon => $"Атака: +{weapon.BonusAttack}",
        Armor armor => $"Захист: +{armor.BonusDefense}",
        Potion { Effect: PotionEffect.Heal } potion => $"Лікування: +{potion.EffectValue} HP",
        Potion { Effect: PotionEffect.BuffAttack } potion => $"Бойовий баф: +{potion.EffectValue} до атаки",
        Potion { Effect: PotionEffect.BuffDefense } potion => $"Бойовий баф: +{potion.EffectValue} до захисту",
        Material => "Алхімічний інгредієнт (використовується у зіллєварінні)",
        _ => string.Empty
    };
    public Weapon? EquippedWeapon => _session.Player.EquippedWeapon;
    public Armor? EquippedArmor => _session.Player.EquippedArmor;
    public string EquippedWeaponName => EquippedWeapon?.Name ?? "Меч не вдягнуто";
    public string EquippedArmorName => EquippedArmor?.Name ?? "Броню не вдягнуто";
    public string PlayerName => _session.Player.Name;
    public AppearanceSettings Appearance => _session.Player.Appearance;
    public int PlayerLevel => _session.Player.Level;
    public string PlayerHealth => $"{_session.Player.Health} / {_session.Player.MaxHealth}";
    public int PlayerAttack => _session.Player.TotalAttackPower;
    public int PlayerDefense => _session.Player.TotalDefense;
    public int StatPoints => _session.Player.StatPoints;
    public bool HasStatPoints => StatPoints > 0;
    public string AttackUpgradeButtonText => $"+{GameConfig.AttackUpgradeBonus} АТК";
    public string DefenseUpgradeButtonText => $"+{GameConfig.DefenseUpgradeBonus} ЗАХ";
    public int Capacity => _session.Player.Inventory.Capacity;
    public int UsedSlots => Items.Count;
    public bool IsEmpty => Items.Count == 0;
    public bool IsCityPaused => _session.CurrentState == GameState.Paused;
    public string PauseMessage => IsCityPaused ? "Місто на паузі. Ресурси не нараховуються, доки відкрито інвентар." : string.Empty;
    public string StatusMessage { get => _statusMessage; private set => SetProperty(ref _statusMessage, value); }
    public RelayCommand EquipCommand { get; }
    public RelayCommand DeleteItemCommand { get; }
    public RelayCommand DeleteAllItemCommand { get; }
    public RelayCommand UnequipWeaponCommand { get; }
    public RelayCommand UnequipArmorCommand { get; }
    public RelayCommand UpgradeAttackCommand { get; }
    public RelayCommand UpgradeDefenseCommand { get; }
    public RelayCommand BackCommand { get; }
    public RelayCommand SelectItemCommand { get; }

    private void Back()
    {
        if (_resumeOnBack && IsCityPaused) _session.ChangeState(GameState.City);
        _navigation.NavigateTo<CityViewModel>();
    }

    private bool CanEquip(Item? item) => IsCityPaused && item is Weapon or Armor &&
        _session.Player.Inventory.HasItem(item) && item.Id != EquippedWeapon?.Id && item.Id != EquippedArmor?.Id;

    private bool CanDelete(Item? item) => IsCityPaused && item is not null &&
        _session.Player.Inventory.HasItem(item);

    private bool CanDeleteAll(Item? item) => IsCityPaused && item is not null &&
        _session.Player.Inventory.GetQuantity(item) > 1;

    private void Delete(Item? item, bool deleteAll)
    {
        if (item is null) return;
        if (deleteAll ? !CanDeleteAll(item) : !CanDelete(item)) return;
        var quantity = deleteAll ? _session.Player.Inventory.GetQuantity(item) : 1;
        if (_session.Player.DiscardItem(item, quantity))
        {
            StatusMessage = quantity == 1
                ? $"Видалено: {item.Name}."
                : $"Видалено: {item.Name} ×{quantity}.";
            _logger.LogDebug("Discarded item {ItemName} (ItemId: {ItemId}, Quantity: {Quantity})", item.Name, item.Id, quantity);
        }
        Refresh();
    }

    private void Equip(Item? item)
    {
        if (!CanEquip(item)) return;
        if (_session.Player.EquipItem(item!))
        {
            StatusMessage = $"Вдягнуто: {item!.Name}.";
            _logger.LogDebug("Equipped item {ItemName} (ItemId: {ItemId})", item.Name, item.Id);
        }
        Refresh();
    }

    private void Unequip(bool weapon)
    {
        if (!IsCityPaused) return;
        if (weapon) _session.Player.UnequipWeapon();
        else _session.Player.UnequipArmor();
        StatusMessage = weapon ? "Меч знято." : "Броню знято.";
        _logger.LogDebug("Unequipped {Slot}", weapon ? "Weapon" : "Armor");
        Refresh();
    }

    private void UpgradeStat(bool attack)
    {
        if (!IsCityPaused || StatPoints <= 0) return;
        var upgraded = attack ? _session.Player.UpgradeAttack() : _session.Player.UpgradeDefense();
        if (upgraded)
        {
            StatusMessage = attack
                ? $"Атаку підвищено на +{GameConfig.AttackUpgradeBonus}."
                : $"Захист підвищено на +{GameConfig.DefenseUpgradeBonus}.";
            _logger.LogDebug("Upgraded player {Stat} (Remaining StatPoints: {StatPoints})",
                attack ? "Attack" : "Defense", _session.Player.StatPoints);
        }
        Refresh();
    }

    private void SelectItem(InventorySlot? slot)
    {
        if (slot?.Stack is null) return;
        _selectedItem = _session.Player.Inventory.GetItems().FirstOrDefault(s => s.Item.Id == slot.Stack.Item.Id);
        RefreshSelection();
    }

    private void RefreshSelection()
    {
        OnPropertyChanged(nameof(SelectedItem));
        OnPropertyChanged(nameof(HasSelection));
        OnPropertyChanged(nameof(HasMultipleSelected));
        OnPropertyChanged(nameof(DeleteButtonText));
        OnPropertyChanged(nameof(SelectedItemStats));
        OnPropertyChanged(nameof(IsEquipmentSelected));
        OnPropertyChanged(nameof(IsSelectedEquipped));
        OnPropertyChanged(nameof(EquipButtonText));
        for (var i = 0; i < Capacity; i++)
        {
            var stack = i < Items.Count ? Items[i] : null;
            var slot = new InventorySlot(i, stack, stack is not null && stack.Item.Id == SelectedItem?.Item.Id);
            if (i == Slots.Count) Slots.Add(slot);
            else if (Slots[i] != slot) Slots[i] = slot;
        }
    }

    private void Refresh()
    {
        Items.Clear();
        foreach (var stack in _session.Player.Inventory.GetItems()) Items.Add(stack);
        if (_selectedItem is not null) _selectedItem = Items.FirstOrDefault(s => s.Item.Id == _selectedItem.Item.Id);
        RefreshSelection();
        OnPropertyChanged(nameof(EquippedWeapon));
        OnPropertyChanged(nameof(EquippedArmor));
        OnPropertyChanged(nameof(EquippedWeaponName));
        OnPropertyChanged(nameof(EquippedArmorName));
        OnPropertyChanged(nameof(PlayerAttack));
        OnPropertyChanged(nameof(PlayerDefense));
        OnPropertyChanged(nameof(StatPoints));
        OnPropertyChanged(nameof(HasStatPoints));
        OnPropertyChanged(nameof(UsedSlots));
        OnPropertyChanged(nameof(IsEmpty));
        CommandManager.InvalidateRequerySuggested();
    }
}
