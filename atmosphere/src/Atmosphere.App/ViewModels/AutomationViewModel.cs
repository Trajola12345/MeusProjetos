using System.Collections.ObjectModel;
using System.Text.Json;
using System.Windows.Input;
using System.Windows.Threading;
using Atmosphere.App.Services;
using Atmosphere.Core.Scheduling;
using Atmosphere.Core.Services;

namespace Atmosphere.App.ViewModels;

public sealed class DayToggle : ObservableObject
{
    private readonly Action _changed;
    private bool _on;
    public DayToggle(int day, string label, bool on, Action changed) { Day = day; Label = label; _on = on; _changed = changed; }
    public int Day { get; }
    public string Label { get; }
    public bool On { get => _on; set { if (Set(ref _on, value)) _changed(); } }
}

public sealed class ScheduleRuleViewModel : ObservableObject
{
    private static readonly string[] DayNames = { "D", "S", "T", "Q", "Q", "S", "S" };
    private static readonly string[] DayNamesEn = { "S", "M", "T", "W", "T", "F", "S" };
    private readonly AutomationViewModel _owner;
    private string _time;
    private ThemeOption? _theme;

    public ScheduleRuleViewModel(AutomationViewModel owner, ScheduleRule rule)
    {
        _owner = owner;
        _time = rule.Time;
        _theme = owner.ThemeOptions.FirstOrDefault(o => o.Id == rule.ThemeId) ?? new ThemeOption(rule.ThemeId, Loc.T("(tema removido)"));
        Days = Enumerable.Range(0, 7).Select(d => new DayToggle(d, Loc.English ? DayNamesEn[d] : DayNames[d], rule.Days.Count == 0 || rule.Days.Contains(d), owner.Save)).ToList();
        RemoveCommand = new RelayCommand(() => owner.Remove(this));
    }

    public IReadOnlyList<DayToggle> Days { get; }
    public ICommand RemoveCommand { get; }
    public ObservableCollection<ThemeOption> ThemeOptions => _owner.ThemeOptions;

    public string Time
    {
        get => _time;
        set
        {
            var v = value.Trim();
            if (v.Length is 3 or 4 && v.All(char.IsDigit)) v = v.PadLeft(4, '0').Insert(2, ":"); // "730" -> "07:30"
            if (!new ScheduleRule { Time = v }.TryGetTime(out var t)) { OnPropertyChanged(); return; }
            Set(ref _time, t.ToString("HH:mm"));
            _owner.Save();
        }
    }

    public ThemeOption? Theme
    {
        get => _theme;
        set { if (value == null) return; if (Set(ref _theme, value)) _owner.Save(); }
    }

    public ScheduleRule ToRule() => new()
    {
        Time = _time,
        ThemeId = _theme?.Id ?? "",
        Days = Days.All(d => d.On) ? new List<int>() : Days.Where(d => d.On).Select(d => d.Day).ToList(),
    };
}

public sealed class HotkeyItemViewModel
{
    public HotkeyItemViewModel(HotkeyDefinition d, bool unavailable) { Label = Loc.T(d.Label); Gesture = d.Gesture; Unavailable = unavailable; }
    public string Label { get; }
    public string Gesture { get; }
    public bool Unavailable { get; }
}

/// <summary>Troca de ambiente por horário e atalhos globais.</summary>
public sealed class AutomationViewModel : ObservableObject
{
    private const string RulesKey = "schedule.rules";
    private const string LastFiredKey = "schedule.lastFired";

    private readonly AppSettings _settings;
    private readonly HotkeyService _hotkeys;
    private readonly Func<string, Task> _apply;
    private readonly Func<bool> _pomodoroOwnsTheme;
    private readonly Action<string, bool> _message;
    private readonly DispatcherTimer _timer;
    private bool _loading;

    public AutomationViewModel(AppSettings settings, HotkeyService hotkeys, Func<string, Task> apply, Func<bool> pomodoroOwnsTheme, Action<string, bool> message)
    {
        _settings = settings;
        _hotkeys = hotkeys;
        _apply = apply;
        _pomodoroOwnsTheme = pomodoroOwnsTheme;
        _message = message;
        AddRuleCommand = new RelayCommand(AddRule);

        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(20) };
        _timer.Tick += async (_, _) => await CheckScheduleAsync();
        _timer.Start();
        ApplyHotkeys();
    }

    public ObservableCollection<ThemeOption> ThemeOptions { get; } = new();
    public ObservableCollection<ScheduleRuleViewModel> Rules { get; } = new();
    public ObservableCollection<HotkeyItemViewModel> Hotkeys { get; } = new();
    public ICommand AddRuleCommand { get; }

    public bool ScheduleEnabled
    {
        get => _settings.GetBool("schedule.enabled", false);
        set
        {
            _settings.SetBool("schedule.enabled", value);
            _settings.Set(LastFiredKey, null); // ao ligar, aplica já o ambiente do horário atual
            OnPropertyChanged();
            if (value) _ = CheckScheduleAsync();
        }
    }

    public bool HotkeysEnabled
    {
        get => _settings.GetBool("hotkeys.enabled", true);
        set { _settings.SetBool("hotkeys.enabled", value); OnPropertyChanged(); ApplyHotkeys(); }
    }

    public string NextChange
    {
        get
        {
            if (!ScheduleEnabled || Rules.Count == 0) return "";
            var cur = ThemeScheduler.Current(Rules.Select(r => r.ToRule()), DateTime.Now);
            if (cur == null) return "";
            var name = ThemeOptions.FirstOrDefault(o => o.Id == cur.Rule.ThemeId)?.Name ?? cur.Rule.ThemeId;
            return Loc.F("Agora a agenda pede: {0} (desde {1}).", name, cur.Since.ToString("HH:mm"));
        }
    }

    public void SetThemes(IEnumerable<ThemeCardViewModel> themes)
    {
        ThemeOptions.Clear();
        foreach (var t in themes) ThemeOptions.Add(new ThemeOption(t.Id, t.Name));
        LoadRules();
    }

    private void LoadRules()
    {
        _loading = true;
        Rules.Clear();
        List<ScheduleRule> rules;
        try { rules = _settings.Get(RulesKey) is { } json ? JsonSerializer.Deserialize<List<ScheduleRule>>(json) ?? new() : DefaultRules(); }
        catch { rules = new(); }
        foreach (var r in rules) Rules.Add(new ScheduleRuleViewModel(this, r));
        _loading = false;
        OnPropertyChanged(nameof(NextChange));
    }

    private List<ScheduleRule> DefaultRules()
    {
        // Sugestão inicial: um ambiente claro de dia e um aconchegante à noite (a agenda começa desligada).
        string Pick(params string[] ids) => ids.FirstOrDefault(id => ThemeOptions.Any(o => o.Id == id)) ?? ThemeOptions.FirstOrDefault()?.Id ?? "";
        return new()
        {
            new ScheduleRule { Time = "07:00", ThemeId = Pick("nature-zen") },
            new ScheduleRule { Time = "19:00", ThemeId = Pick("cozy-cabana") },
        };
    }

    public void Save()
    {
        if (_loading) return;
        _settings.Set(RulesKey, JsonSerializer.Serialize(Rules.Select(r => r.ToRule()).ToList()));
        _settings.Set(LastFiredKey, null);
        OnPropertyChanged(nameof(NextChange));
        if (ScheduleEnabled) _ = CheckScheduleAsync();
    }

    public void Remove(ScheduleRuleViewModel r) { Rules.Remove(r); Save(); }

    private void AddRule()
    {
        var last = Rules.LastOrDefault()?.ToRule();
        var time = last != null && last.TryGetTime(out var t) ? t.AddHours(2).ToString("HH:mm") : "08:00";
        Rules.Add(new ScheduleRuleViewModel(this, new ScheduleRule { Time = time, ThemeId = ThemeOptions.FirstOrDefault()?.Id ?? "" }));
        Save();
    }

    private async Task CheckScheduleAsync()
    {
        OnPropertyChanged(nameof(NextChange));
        if (!ScheduleEnabled) return;
        if (_pomodoroOwnsTheme()) return; // durante o Pomodoro, ele manda no ambiente
        var due = ThemeScheduler.ToFire(Rules.Select(r => r.ToRule()), DateTime.Now, _settings.Get(LastFiredKey));
        if (due == null) return;
        _settings.Set(LastFiredKey, due.Key);
        if (ThemeOptions.All(o => o.Id != due.Rule.ThemeId)) return;
        Log.Write($"Agenda: aplicando {due.Rule.ThemeId} (regra das {due.Rule.Time}).");
        await _apply(due.Rule.ThemeId);
    }

    private void ApplyHotkeys()
    {
        if (HotkeysEnabled) _hotkeys.Enable(HotkeyService.Defaults); else _hotkeys.Disable();
        Hotkeys.Clear();
        foreach (var d in HotkeyService.Defaults) Hotkeys.Add(new HotkeyItemViewModel(d, HotkeysEnabled && _hotkeys.Unavailable.Contains(d.Id)));
        if (HotkeysEnabled && _hotkeys.Unavailable.Count > 0)
            Log.Write($"{_hotkeys.Unavailable.Count} atalho(s) já usados por outro programa.");
    }
}
