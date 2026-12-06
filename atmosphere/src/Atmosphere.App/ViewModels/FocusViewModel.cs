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

        RecoverNotifications();
        RefreshStats();
    }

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
        PomodoroPhase.Focus => _timer.IsPaused ? "Foco (pausado)" : "Foco",
        PomodoroPhase.ShortBreak => _timer.IsPaused ? "Pausa curta (pausada)" : "Pausa curta",
        PomodoroPhase.LongBreak => _timer.IsPaused ? "Pausa longa (pausada)" : "Pausa longa",
        _ => "Pronto para focar",
    };
    public string Remaining => Format(_timer.Remaining);
    public double Progress => _timer.Phase == PomodoroPhase.Idle ? 0 : _timer.Progress;
    public string StartPauseLabel => _timer.Phase == PomodoroPhase.Idle ? "Começar foco" : _timer.IsPaused ? "Continuar" : "Pausar";
    public string SessionsLabel => $"{_timer.CompletedFocusSessions} de {_timer.Settings.SessionsBeforeLongBreak} até a pausa longa";

    // Estatísticas
    public string TodayLabel => FormatMinutes(_stats.TodayMinutes);
    public string WeekLabel => FormatMinutes(_stats.WeekMinutes);
    public int CompletedToday => _stats.CompletedToday;
    public string StreakLabel => _stats.StreakDays == 1 ? "1 dia" : $"{_stats.StreakDays} dias";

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
        ThemeOptions.Add(new ThemeOption(null, "Não trocar"));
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
                    _store.LogFocusSession(new FocusSession { StartedAt = _focusStartedAt, Seconds = (int)c.FocusElapsed.TotalSeconds, Completed = c.Completed, ThemeId = _activeThemeId() });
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

    public void RefreshStats()
    {
        _stats = FocusStatistics.From(_store.GetFocusSessions(DateTimeOffset.Now.AddDays(-60)), DateTime.Now);
        Week.Clear();
        var max = Math.Max(30, _stats.Last7Days.Max(d => d.Minutes));
        var culture = new System.Globalization.CultureInfo("pt-BR");
        foreach (var d in _stats.Last7Days)
            Week.Add(new DayBar(d.Day.ToString("ddd", culture).TrimEnd('.'), d.Minutes, 4 + 96 * d.Minutes / max, $"{d.Day:dd/MM}: {FormatMinutes(d.Minutes)}"));
        foreach (var p in new[] { nameof(TodayLabel), nameof(WeekLabel), nameof(CompletedToday), nameof(StreakLabel) }) OnPropertyChanged(p);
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
