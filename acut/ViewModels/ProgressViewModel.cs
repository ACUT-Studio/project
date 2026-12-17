using System.Collections.ObjectModel;
using System.Windows.Input;
using Acut.Core.Domain.Progress;
using Acut.Core.Services;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace acut.ViewModels;

public sealed class SkillRow : ViewModelBase
{
    private string _state;
    private string _hint;
    private double _x;
    private double _y;
    private bool _isSelected;
    private bool _justUnlocked;

    public SkillRow(Skill skill, string state, string hint, double x = 0, double y = 0, bool isSelected = false)
    {
        Skill = skill;
        _state = state;
        _hint = hint;
        _x = x;
        _y = y;
        _isSelected = isSelected;
    }

    public Skill Skill { get; }

    public string State
    {
        get => _state;
        internal set
        {
            if (!SetProperty(ref _state, value)) return;
            OnPropertyChanged(nameof(IsLocked));
            OnPropertyChanged(nameof(IsAvailable));
            OnPropertyChanged(nameof(IsUnlocked));
        }
    }

    public string Hint
    {
        get => _hint;
        internal set => SetProperty(ref _hint, value);
    }

    public double X
    {
        get => _x;
        internal set => SetProperty(ref _x, value);
    }

    public double Y
    {
        get => _y;
        internal set => SetProperty(ref _y, value);
    }

    public bool IsSelected
    {
        get => _isSelected;
        internal set => SetProperty(ref _isSelected, value);
    }

    public bool JustUnlocked
    {
        get => _justUnlocked;
        internal set => SetProperty(ref _justUnlocked, value);
    }

    public string Prerequisites => Skill.Prerequisites.Count == 0 ? "Немає" :
        string.Join(", ", Skill.Prerequisites.Select(s => $"{s.Name} ({(s.IsUnlocked ? "вивчена" : "не вивчена")})"));

    public bool IsLocked => State == "Заблокована";
    public bool IsAvailable => State == "Доступна";
    public bool IsUnlocked => State == "Вивчена";

    internal void RefreshPrerequisites() => OnPropertyChanged(nameof(Prerequisites));
}

public sealed record SkillEdge(
    double X1,
    double Y1,
    double X2,
    double Y2,
    bool IsParentUnlocked,
    bool IsBothUnlocked);

public sealed record QuestRow(Quest Quest, int Progress, string State);
public sealed record AchievementRow(Achievement Achievement, string State, string Date);

/// <summary>Відображає реальний прогрес сесії; правила вивчення й нагород залишаються в Core.</summary>
public sealed class ProgressViewModel : ViewModelBase
{
    public const double TreeCanvasWidth = 480;
    public const double TreeCanvasHeight = 340;
    private const double NodeWidth = 128;
    private const double NodeIconCenterY = 38;

    private readonly GameSession _session;
    private readonly Action _refreshCity;
    private readonly ILogger<ProgressViewModel> _logger;
    private string _statusMessage = string.Empty;
    private int? _selectedSkillId;
    private int? _justUnlockedSkillId;

    public ProgressViewModel(GameSession session, Action refreshCity, ILogger<ProgressViewModel>? logger = null)
    {
        _session = session;
        _refreshCity = refreshCity;
        _logger = logger ?? NullLogger<ProgressViewModel>.Instance;
        SelectSkillCommand = new RelayCommand(p => SelectSkill(p as SkillRow));
        LearnCommand = new RelayCommand(p => Learn(p as SkillRow ?? SelectedSkill), p => CanLearn(p as SkillRow ?? SelectedSkill));
        ClaimRewardCommand = new RelayCommand(p => Claim(p as QuestRow), p => CanClaim(p as QuestRow));
        Refresh();
    }

    public ObservableCollection<SkillRow> Skills { get; } = new();
    public ObservableCollection<SkillEdge> SkillEdges { get; } = new();
    public ObservableCollection<QuestRow> Quests { get; } = new();
    public ObservableCollection<AchievementRow> Achievements { get; } = new();

    public SkillRow? SelectedSkill => Skills.FirstOrDefault(s => s.Skill.Id == _selectedSkillId) ?? Skills.FirstOrDefault();
    public bool HasSelectedSkill => SelectedSkill is not null;

    public int SkillPoints => _session.Player.SkillTree.SkillPoints;
    public string StatusMessage { get => _statusMessage; private set => SetProperty(ref _statusMessage, value); }
    public RelayCommand SelectSkillCommand { get; }
    public RelayCommand LearnCommand { get; }
    public RelayCommand ClaimRewardCommand { get; }

    private void SelectSkill(SkillRow? row)
    {
        if (row is null || _selectedSkillId == row.Skill.Id) return;
        _selectedSkillId = row.Skill.Id;
        _justUnlockedSkillId = null;
        StatusMessage = string.Empty;
        RefreshSkills();
    }

    private bool CanLearn(SkillRow? row) => _session.CurrentState == GameState.City && row is not null &&
        _session.Player.SkillTree.Skills.Contains(row.Skill) && _session.Player.SkillTree.CanUnlock(row.Skill);

    private bool CanClaim(QuestRow? row) => _session.CurrentState == GameState.City && row is not null &&
        _session.Player.QuestLog.AllQuests.Contains(row.Quest) && row.Quest.Status == QuestStatus.Completed;

    private void Learn(SkillRow? row)
    {
        if (!CanLearn(row)) return;
        _selectedSkillId = row!.Skill.Id;
        if (_session.Player.SkillTree.Unlock(row.Skill))
        {
            _justUnlockedSkillId = row.Skill.Id;
            StatusMessage = $"Відкрито навичку: {row.Skill.Name}.";
            _logger.LogInformation(
                "Unlocked skill {SkillName} (SkillId: {SkillId}, RemainingSkillPoints: {SkillPoints})",
                row.Skill.Name, row.Skill.Id, SkillPoints);
        }
        else
        {
            _justUnlockedSkillId = null;
            StatusMessage = _session.Player.SkillTree.LastFailureReason ?? string.Empty;
            _logger.LogDebug("Skill unlock rejected for {SkillName}: {Reason}", row.Skill.Name, StatusMessage);
        }
        _refreshCity();
    }

    private void Claim(QuestRow? row)
    {
        if (!CanClaim(row)) return;
        _session.Player.QuestLog.ClaimReward(row!.Quest, _session.Player);
        StatusMessage = $"Отримано нагороду: {row.Quest.Title}.";
        _logger.LogInformation(
            "Claimed reward for quest {QuestTitle} (QuestId: {QuestId}, Gold: {RewardGold}, XP: {RewardExperience})",
            row.Quest.Title, row.Quest.Id, row.Quest.RewardGold, row.Quest.RewardExperience);
        _refreshCity();
    }

    public void Refresh()
    {
        OnPropertyChanged(nameof(SkillPoints));
        RefreshSkills();
        Synchronize(Quests, _session.Player.QuestLog.AllQuests.Select(q => new QuestRow(q, q.Progress, q.Status switch
        {
            QuestStatus.Completed => "Виконано",
            QuestStatus.RewardClaimed => "Нагороду отримано",
            QuestStatus.InProgress => "Виконується",
            _ => "Не розпочато"
        })));
        Synchronize(Achievements, _session.Player.Achievements.Achievements.Select(a => new AchievementRow(a,
            a.IsUnlocked ? "Здобуто" : "Заблоковано",
            a.UnlockedAt?.ToLocalTime().ToString("dd.MM.yyyy HH:mm") ?? "Ще не здобуто")));
        CommandManager.InvalidateRequerySuggested();
    }

    private void RefreshSkills()
    {
        var allSkills = _session.Player.SkillTree.Skills;
        if (_selectedSkillId is null || allSkills.All(s => s.Id != _selectedSkillId))
        {
            var initial = allSkills.FirstOrDefault(s => _session.Player.SkillTree.CanUnlock(s)) ?? allSkills.FirstOrDefault();
            _selectedSkillId = initial?.Id;
        }

        var centers = ComputeTreeLayout(allSkills);
        var sameOrder = Skills.Count == allSkills.Count &&
            !allSkills.Where((skill, idx) => Skills[idx].Skill.Id != skill.Id).Any();

        if (!sameOrder)
            Skills.Clear();

        for (var i = 0; i < allSkills.Count; i++)
        {
            var s = allSkills[i];
            var (cx, cy) = centers[s.Id];
            var state = s.IsUnlocked ? "Вивчена" : _session.Player.SkillTree.CanUnlock(s) ? "Доступна" : "Заблокована";
            var hint = _session.Player.SkillTree.GetUnlockFailureReason(s) ?? "Можна відкрити";
            var x = cx - NodeWidth / 2.0;
            var y = cy - NodeIconCenterY;
            var isSelected = s.Id == _selectedSkillId;
            var justUnlocked = s.Id == _justUnlockedSkillId && s.IsUnlocked;

            if (sameOrder)
            {
                var existing = Skills[i];
                existing.State = state;
                existing.Hint = hint;
                existing.X = x;
                existing.Y = y;
                existing.IsSelected = isSelected;
                existing.JustUnlocked = justUnlocked;
                existing.RefreshPrerequisites();
            }
            else
            {
                var created = new SkillRow(s, state, hint, x, y, isSelected) { JustUnlocked = justUnlocked };
                Skills.Add(created);
            }
        }

        var edges = new List<SkillEdge>();
        foreach (var skill in allSkills)
        {
            if (!centers.TryGetValue(skill.Id, out var childPos)) continue;
            foreach (var prereq in skill.Prerequisites)
            {
                if (!centers.TryGetValue(prereq.Id, out var parentPos)) continue;
                edges.Add(new SkillEdge(
                    parentPos.X, parentPos.Y,
                    childPos.X, childPos.Y,
                    prereq.IsUnlocked,
                    prereq.IsUnlocked && skill.IsUnlocked));
            }
        }

        Synchronize(SkillEdges, edges);
        OnPropertyChanged(nameof(SelectedSkill));
        OnPropertyChanged(nameof(HasSelectedSkill));
        CommandManager.InvalidateRequerySuggested();
    }

    private static Dictionary<int, (double X, double Y)> ComputeTreeLayout(IReadOnlyList<Skill> skills)
    {
        var depths = new Dictionary<int, int>();
        int GetDepth(Skill skill, HashSet<int> visiting)
        {
            if (depths.TryGetValue(skill.Id, out var cached)) return cached;
            if (!visiting.Add(skill.Id) || skill.Prerequisites.Count == 0)
                return depths[skill.Id] = 0;

            var maxParent = 0;
            foreach (var p in skill.Prerequisites)
                maxParent = Math.Max(maxParent, GetDepth(p, visiting) + 1);
            visiting.Remove(skill.Id);
            return depths[skill.Id] = maxParent;
        }

        foreach (var s in skills)
            GetDepth(s, new HashSet<int>());

        var grouped = skills
            .GroupBy(s => depths[s.Id])
            .OrderBy(g => g.Key)
            .ToList();

        var centers = new Dictionary<int, (double X, double Y)>();
        var levelCount = grouped.Count;
        const double topY = 76;
        const double bottomY = 248;

        for (var levelIndex = 0; levelIndex < levelCount; levelIndex++)
        {
            var levelSkills = grouped[levelIndex].ToList();
            var y = levelCount == 1
                ? TreeCanvasHeight / 2.0
                : topY + levelIndex * (bottomY - topY) / (levelCount - 1);

            var count = levelSkills.Count;
            const double sideMargin = 116;
            for (var i = 0; i < count; i++)
            {
                var x = count == 1
                    ? TreeCanvasWidth / 2.0
                    : sideMargin + i * (TreeCanvasWidth - 2 * sideMargin) / (count - 1);
                centers[levelSkills[i].Id] = (x, y);
            }
        }

        return centers;
    }

    private static void Synchronize<T>(ObservableCollection<T> target, IEnumerable<T> source)
    {
        var index = 0;
        foreach (var value in source)
        {
            if (index == target.Count) target.Add(value);
            else if (!EqualityComparer<T>.Default.Equals(target[index], value)) target[index] = value;
            index++;
        }
        while (target.Count > index) target.RemoveAt(target.Count - 1);
    }
}
