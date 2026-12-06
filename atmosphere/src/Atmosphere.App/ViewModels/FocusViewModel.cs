using System.Collections.ObjectModel;
using System.Text.Json;
using System.Windows.Input;
using System.Windows.Threading;
using Atmosphere.App.Services;
using Atmosphere.Core.Abstractions;
using Atmosphere.Core.Focus;
using Atmosphere.Core.Models;
using Atmosphere.Core.Services;
using Atmosphere.Windows;

namespace Atmosphere.App.ViewModels;

public sealed record ThemeOption(string? Id, string Name);
public sealed record DayBar(string Label, double Minutes, double Height, string Tooltip);

public sealed class TaskRowViewModel : ObservableObject
{
    private readonly FocusViewModel _owner;
    public TaskRowViewModel(FocusViewModel owner, TaskItem item)
    {
        _owner = owner; Item = item;
        RemoveCommand = new RelayCommand(() => owner.RemoveTask(this));
        SelectCommand = new RelayCommand(() => owner.CurrentTask = this);
        MoreCommand = new RelayCommand(() => { Item.Estimate = Math.Min(20, Item.Estimate + 1); owner.SaveTask(this); Notify(); });
        LessCommand = new RelayCommand(() => { Item.Estimate = Math.Max(1, Item.Estimate - 1); owner.SaveTask(this); Notify(); });
    }
    public TaskItem Item { get; }
    public string Title => Item.Title;
    public bool Done
    {
        get => Item.Done;
        set { if (value == Item.Done) return; Item.DoneAt = value ? DateTimeOffset.Now : null; _owner.SaveTask(this); _owner.TaskCompletionChanged(this); Notify(); }
    }
    public string PomodoroText => $"{Item.Pomodoros}/{Item.Estimate} 🍅";
    public bool IsCurrent => _owner.CurrentTask == this;
    public ICommand RemoveCommand { get; }
    public ICommand SelectCommand { get; }
    public ICommand MoreCommand { get; }
    public ICommand LessCommand { get; }
    public void Notify() { OnPropertyChanged(nameof(Done)); OnPropertyChanged(nameof(PomodoroText)); OnPropertyChanged(nameof(IsCurrent)); }
}

public sealed class AchievementViewModel
{
    public AchievementViewModel(AchievementProgress p, bool english)
    {
        Glyph = p.Definition.Glyph;
        Title = english ? p.Definition.TitleEn : p.Definition.Title;
        Description = english ? p.Definition.DescriptionEn : p.Definition.Description;
        Unlocked = p.Unlocked; Progress = p.Progress; ProgressText = p.ProgressText;
    }
    public string Glyph { get; }
    public string Title { get; }
    public string Description { get; }
    public bool Unlocked { get; }
    public double Progress { get; }
    public string ProgressText { get; }
    public double Opacity => Unlocked ? 1 : 0.45;
}

/// <summary>Pomodoro, modo foco (sem notificações), troca de ambiente/som entre foco e pausa, e estatísticas.</summary>
public sealed class FocusViewModel : ObservableObject
{
    private const string FocusBackupKey = "focus.notificationsBackup";

    private readonly PomodoroTimer _timer;
    private readonly AppSettings _settings;
    private readonly IStateStore _store;
    private readonly FocusModeService _focusMode;
    private readonly MixerViewModel _mixer;
    private readonly Func<string, Task> _applyTheme;
    private readonly Func<string?> _activeThemeId;
    private readonly DispatcherTimer _tick;
    private DateTimeOffset _focusStartedAt;
    private FocusStatistics _stats = FocusStatistics.From(Array.Empty<FocusSession>(), DateTime.Now);

    public FocusViewModel(AppSettings settings, IStateStore store, FocusModeService focusMode, MixerViewModel mixer,
        Func<string, Task> applyTheme, Func<string?> activeThemeId)
    {
        _settings = settings;
        _store = store;
        _focusMode = focusMode;
        _mixer = mixer;
        _applyTheme = applyTheme;
        _activeThemeId = activeThemeId;

        _timer = new PomodoroTimer(new PomodoroSettings
        {
            FocusMinutes = settings.GetInt("pomodoro.focus", 25),
            ShortBreakMinutes = settings.GetInt("pomodoro.short", 5),
            LongBreakMinutes = settings.GetInt("pomodoro.long", 15),
            SessionsBeforeLongBreak = settings.GetInt("pomodoro.longEvery", 4),
            AutoContinue = settings.GetBool("pomodoro.autoContinue", true),
        });
        _timer.PhaseChanged += OnPhaseChanged;

        StartPauseCommand = new RelayCommand(StartPause);
        SkipCommand = new RelayCommand(() => _timer.Skip(), () => _timer.Phase != PomodoroPhase.Idle);
        StopCommand = new RelayCommand(() => _timer.Stop(), () => _timer.Phase != PomodoroPhase.Idle);

        _tick = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
        _tick.Tick += (_, _) => { _timer.Tick(); Refresh(); };
        _tick.Start();

        AddTaskCommand = new RelayCommand(AddTask);
        ClearCurrentTaskCommand = new RelayCommand(() => CurrentTask = null);
        RecoverNotifications();
        LoadTasks();
        RefreshStats(announce: false);
    }

    // ───────────── Tarefas do dia ─────────────

    private TaskRowViewModel? _currentTask;
    private string _newTaskTitle = "";
    public ObservableCollection<TaskRowViewModel> Tasks { get; } = new();
    public ICommand AddTaskCommand { get; }
    public ICommand ClearCurrentTaskCommand { get; }
    public string NewTaskTitle { get => _newTaskTitle; set => Set(ref _newTaskTitle, value ?? ""); }
    public bool HasTasks => Tasks.Count > 0;
    public string TasksSummary => Tasks.Count == 0 ? "" : Loc.F("{0} de {1} concluídas hoje", Tasks.Count(t => t.Done), Tasks.Count);

    public TaskRowViewModel? CurrentTask
    {
        get => _currentTask;
        set
        {
            if (value?.Done == true) value = null;
            if (!Set(ref _currentTask, value)) return;
            _settings.Set("tasks.current", value?.Item.Id.ToString());
            foreach (var t in Tasks) t.Notify();
            OnPropertyChanged(nameof(CurrentTaskTitle));
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }
    public string? CurrentTaskTitle => _currentTask?.Title;

    private void LoadTasks()
    {
        Tasks.Clear();
        foreach (var t in _store.GetTasks(DateTimeOffset.Now.Date)) Tasks.Add(new TaskRowViewModel(this, t));
        var id = _settings.Get("tasks.current");
        _currentTask = Tasks.FirstOrDefault(t => t.Item.Id.ToString() == id && !t.Done);
        AfterTasksChanged();
    }

    private void AddTask()
    {
        var title = NewTaskTitle.Trim();
        if (title.Length == 0) return;
        var item = new TaskItem { Title = title.Length > 200 ? title[..200] : title, SortOrder = Tasks.Count };
        _store.AddTask(item);
        var row = new TaskRowViewModel(this, item);
        Tasks.Add(row);
        NewTaskTitle = "";
        CurrentTask ??= row;
        AfterTasksChanged();
    }

    public void RemoveTask(TaskRowViewModel t)
    {
        _store.DeleteTask(t.Item.Id);
        Tasks.Remove(t);
        if (CurrentTask == t) CurrentTask = Tasks.FirstOrDefault(x => !x.Done);
        AfterTasksChanged();
    }

    public void SaveTask(TaskRowViewModel t)
    {
        try { _store.UpdateTask(t.Item); } catch (Exception ex) { Log.Write("Salvar tarefa", ex); }
        AfterTasksChanged();
    }

    public void TaskCompletionChanged(TaskRowViewModel t)
    {
        if (t.Done && CurrentTask == t) CurrentTask = Tasks.FirstOrDefault(x => !x.Done);
        if (t.Done) RefreshStats();
    }

    private void AfterTasksChanged()
    {
        OnPropertyChanged(nameof(HasTasks));
        OnPropertyChanged(nameof(TasksSummary));
        OnPropertyChanged(nameof(CurrentTask));
        OnPropertyChanged(nameof(CurrentTaskTitle));
    }

    // ───────────── Metas e conquistas ─────────────

    public ObservableCollection<AchievementViewModel> AchievementList { get; } = new();
    public event EventHandler<string>? AchievementUnlocked;
    public int DailyGoalMinutes
    {
        get => _settings.GetInt("goal.dailyMinutes", 100);
        set { _settings.SetInt("goal.dailyMinutes", Math.Clamp(value, 10, 960)); OnPropertyChanged(); RefreshStats(); }
    }
    public double GoalProgress => Math.Clamp(_stats.TodayMinutes / Math.Max(1, DailyGoalMinutes), 0, 1);
    public string GoalLabel => Loc.F("{0} de {1} min", _stats.TodayMinutes.ToString("0"), DailyGoalMinutes);
    public bool GoalReached => _stats.TodayMinutes >= DailyGoalMinutes;
    private int _goalStreak;
    public string GoalStreakLabel => _goalStreak == 1 ? Loc.T("1 dia batendo a meta") : Loc.F("{0} dias seguidos batendo a meta", _goalStreak);
    public string AchievementsSummary => Loc.F("{0} de {1} conquistas", AchievementList.Count(a => a.Unlocked), AchievementList.Count);

    /// <summary>Idioma das conquistas (definido pelo app).</summary>
    public static bool English { get; set; }

    public ObservableCollection<ThemeOption> ThemeOptions { get; } = new();
    public ObservableCollection<DayBar> Week { get; } = new();

    public ICommand StartPauseCommand { get; }
    public ICommand SkipCommand { get; }
    public ICommand StopCommand { get; }

    public event EventHandler? Changed;

    public PomodoroPhase Phase => _timer.Phase;
    public bool IsRunning => _timer.Phase != PomodoroPhase.Idle && !_timer.IsPaused;
    public bool IsActive => _timer.Phase != PomodoroPhase.Idle;
    public string PhaseLabel => _timer.Phase switch
    {
        PomodoroPhase.Focus => _timer.IsPaused ? Loc.T("Foco (pausado)") : Loc.T("Foco"),
        PomodoroPhase.ShortBreak => _timer.IsPaused ? Loc.T("Pausa curta (pausada)") : Loc.T("Pausa curta"),
        PomodoroPhase.LongBreak => _timer.IsPaused ? Loc.T("Pausa longa (pausada)") : Loc.T("Pausa longa"),
        _ => Loc.T("Pronto para focar"),
    };
    public string Remaining => Format(_timer.Remaining);
    public double Progress => _timer.Phase == PomodoroPhase.Idle ? 0 : _timer.Progress;
    public string StartPauseLabel => _timer.Phase == PomodoroPhase.Idle ? Loc.T("Começar foco") : _timer.IsPaused ? Loc.T("Continuar") : Loc.T("Pausar");
    public string SessionsLabel => Loc.F("{0} de {1} até a pausa longa", _timer.CompletedFocusSessions, _timer.Settings.SessionsBeforeLongBreak);

    // Estatísticas
    public string TodayLabel => FormatMinutes(_stats.TodayMinutes);
    public string TodayFocusLabel => Loc.F("Hoje: {0} de foco", TodayLabel);
    public string WeekLabel => FormatMinutes(_stats.WeekMinutes);
    public int CompletedToday => _stats.CompletedToday;
    public string StreakLabel => _stats.StreakDays == 1 ? Loc.T("1 dia") : Loc.F("{0} dias", _stats.StreakDays);

    // Configurações
    public int FocusMinutes { get => _timer.Settings.FocusMinutes; set { _timer.Settings.FocusMinutes = Math.Clamp(value, 1, 180); _settings.SetInt("pomodoro.focus", _timer.Settings.FocusMinutes); OnPropertyChanged(); Refresh(); } }
    public int ShortBreakMinutes { get => _timer.Settings.ShortBreakMinutes; set { _timer.Settings.ShortBreakMinutes = Math.Clamp(value, 1, 60); _settings.SetInt("pomodoro.short", _timer.Settings.ShortBreakMinutes); OnPropertyChanged(); } }
    public int LongBreakMinutes { get => _timer.Settings.LongBreakMinutes; set { _timer.Settings.LongBreakMinutes = Math.Clamp(value, 1, 90); _settings.SetInt("pomodoro.long", _timer.Settings.LongBreakMinutes); OnPropertyChanged(); } }
    public bool AutoContinue { get => _timer.Settings.AutoContinue; set { _timer.Settings.AutoContinue = value; _settings.SetBool("pomodoro.autoContinue", value); OnPropertyChanged(); } }
    public bool SilenceNotifications { get => _settings.GetBool("focus.silence", true); set { _settings.SetBool("focus.silence", value); OnPropertyChanged(); } }
    public bool PlayBell { get => _settings.GetBool("focus.bell", true); set { _settings.SetBool("focus.bell", value); OnPropertyChanged(); } }
    public bool PauseSoundsOnBreak { get => _settings.GetBool("focus.pauseSoundsOnBreak", false); set { _settings.SetBool("focus.pauseSoundsOnBreak", value); OnPropertyChanged(); } }

    public ThemeOption? FocusTheme
    {
        get => ThemeOptions.FirstOrDefault(o => o.Id == _settings.Get("focus.theme")) ?? ThemeOptions.FirstOrDefault();
        set { if (value == null) return; _settings.Set("focus.theme", value.Id); OnPropertyChanged(); }
    }

    public ThemeOption? BreakTheme
    {
        get => ThemeOptions.FirstOrDefault(o => o.Id == _settings.Get("focus.breakTheme")) ?? ThemeOptions.FirstOrDefault();
        set { if (value == null) return; _settings.Set("focus.breakTheme", value.Id); OnPropertyChanged(); }
    }

    public void SetThemes(IEnumerable<ThemeCardViewModel> themes)
    {
        ThemeOptions.Clear();
        ThemeOptions.Add(new ThemeOption(null, Loc.T("Não trocar")));
        foreach (var t in themes) ThemeOptions.Add(new ThemeOption(t.Id, t.Name));
        OnPropertyChanged(nameof(FocusTheme));
        OnPropertyChanged(nameof(BreakTheme));
    }

    public void StartPause()
    {
        if (_timer.Phase == PomodoroPhase.Idle) _timer.StartFocus();
        else if (_timer.IsPaused) _timer.Resume();
        else _timer.Pause();
        Refresh();
    }

    private async void OnPhaseChanged(object? sender, PhaseChange c)
    {
        try
        {
            if (c.From == PomodoroPhase.Focus)
            {
                if (c.FocusElapsed >= TimeSpan.FromMinutes(1))
                {
                    _store.LogFocusSession(new FocusSession { StartedAt = _focusStartedAt, Seconds = (int)c.FocusElapsed.TotalSeconds, Completed = c.Completed, ThemeId = _activeThemeId(), TaskId = _currentTask?.Item.Id });
                    if (c.Completed && _currentTask != null) { _currentTask.Item.Pomodoros++; SaveTask(_currentTask); _currentTask.Notify(); }
                }
                EndFocusMode();
                RefreshStats();
            }
            if (c.Completed && PlayBell) _mixer.PlayBell();

            switch (c.To)
            {
                case PomodoroPhase.Focus:
                    _focusStartedAt = DateTimeOffset.Now;
                    if (SilenceNotifications) BeginFocusMode();
                    if (FocusTheme?.Id is { } ft && ft != _activeThemeId()) await _applyTheme(ft);
                    if (PauseSoundsOnBreak && _mixer.ActiveChannels.Any()) _mixer.IsPlaying = true;
                    break;
                case PomodoroPhase.ShortBreak or PomodoroPhase.LongBreak:
                    if (BreakTheme?.Id is { } bt && bt != _activeThemeId()) await _applyTheme(bt);
                    if (PauseSoundsOnBreak) _mixer.IsPlaying = false;
                    break;
            }
        }
        catch (Exception ex) { Log.Write("Troca de fase do Pomodoro", ex); }
        Refresh();
    }

    private void BeginFocusMode()
    {
        try
        {
            if (_settings.Get(FocusBackupKey) != null) return; // já silenciado
            var before = _focusMode.Silence();
            _settings.Set(FocusBackupKey, JsonSerializer.Serialize(before));
        }
        catch (Exception ex) { Log.Write("Modo foco", ex); }
    }

    public void EndFocusMode()
    {
        try
        {
            var json = _settings.Get(FocusBackupKey);
            if (json == null) return;
            _focusMode.Restore(JsonSerializer.Deserialize<RegistryValueSnapshot>(json)!);
            _settings.Set(FocusBackupKey, null);
        }
        catch (Exception ex) { Log.Write("Modo foco (restaurar)", ex); }
    }

    /// <summary>Se o app fechou no meio de um foco, devolve as notificações ao abrir.</summary>
    private void RecoverNotifications() => EndFocusMode();

    public void RefreshStats() => RefreshStats(announce: true);

    public void RefreshStats(bool announce)
    {
        var all = _store.GetFocusSessions(DateTimeOffset.MinValue);
        _stats = FocusStatistics.From(all.Where(x => x.StartedAt > DateTimeOffset.Now.AddDays(-60)), DateTime.Now);
        try
        {
            var input = new Achievements.Input(all, _store.CountDoneTasks(), DailyGoalMinutes, DateTime.Now);
            var res = Achievements.Evaluate(input);
            _goalStreak = Achievements.GoalStreak(input);
            AchievementList.Clear();
            foreach (var a in res.OrderByDescending(a => a.Unlocked).ThenByDescending(a => a.Progress)) AchievementList.Add(new AchievementViewModel(a, English));
            var seen = (_settings.Get("achievements.seen") ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries).ToHashSet();
            var fresh = res.Where(a => a.Unlocked && !seen.Contains(a.Definition.Id)).ToList();
            if (fresh.Count > 0)
            {
                _settings.Set("achievements.seen", string.Join(",", seen.Concat(fresh.Select(a => a.Definition.Id))));
                if (announce) foreach (var a in fresh) AchievementUnlocked?.Invoke(this, English ? a.Definition.TitleEn : a.Definition.Title);
            }
        }
        catch (Exception ex) { Log.Write("Conquistas", ex); }
        foreach (var p in new[] { nameof(GoalProgress), nameof(GoalLabel), nameof(GoalReached), nameof(GoalStreakLabel), nameof(AchievementsSummary) }) OnPropertyChanged(p);
        Week.Clear();
        var max = Math.Max(30, _stats.Last7Days.Max(d => d.Minutes));
        var culture = Loc.Culture;
        foreach (var d in _stats.Last7Days)
            Week.Add(new DayBar(d.Day.ToString("ddd", culture).TrimEnd('.'), d.Minutes, 4 + 96 * d.Minutes / max, $"{d.Day:dd/MM}: {FormatMinutes(d.Minutes)}"));
        foreach (var p in new[] { nameof(TodayLabel), nameof(TodayFocusLabel), nameof(WeekLabel), nameof(CompletedToday), nameof(StreakLabel) }) OnPropertyChanged(p);
    }

    private void Refresh()
    {
        foreach (var p in new[] { nameof(Phase), nameof(IsRunning), nameof(IsActive), nameof(PhaseLabel), nameof(Remaining), nameof(Progress), nameof(StartPauseLabel), nameof(SessionsLabel) })
            OnPropertyChanged(p);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private static string Format(TimeSpan t) => $"{(int)t.TotalMinutes:00}:{t.Seconds:00}";
    private static string FormatMinutes(double m) => m < 60 ? $"{m:0} min" : $"{(int)(m / 60)} h {m % 60:00} min";
}
