namespace Atmosphere.Core.Focus;

public enum PomodoroPhase { Idle, Focus, ShortBreak, LongBreak }

public sealed class PomodoroSettings
{
    public int FocusMinutes { get; set; } = 25;
    public int ShortBreakMinutes { get; set; } = 5;
    public int LongBreakMinutes { get; set; } = 15;
    public int SessionsBeforeLongBreak { get; set; } = 4;
    /// <summary>Começa a próxima fase sozinho ao terminar a anterior.</summary>
    public bool AutoContinue { get; set; } = true;
}

public sealed record PhaseChange(PomodoroPhase From, PomodoroPhase To, bool Completed, TimeSpan FocusElapsed);

/// <summary>
/// Cronômetro Pomodoro baseado em horário real (não acumula erro do timer da interface).
/// A interface chama <see cref="Tick"/> periodicamente.
/// </summary>
public sealed class PomodoroTimer
{
    private readonly Func<DateTimeOffset> _clock;
    private DateTimeOffset _phaseEnd;
    private DateTimeOffset _phaseStart;
    private TimeSpan _pausedRemaining;

    public PomodoroTimer(PomodoroSettings settings, Func<DateTimeOffset>? clock = null)
    {
        Settings = settings;
        _clock = clock ?? (() => DateTimeOffset.Now);
    }

    public PomodoroSettings Settings { get; }
    public PomodoroPhase Phase { get; private set; } = PomodoroPhase.Idle;
    public bool IsPaused { get; private set; }
    public int CompletedFocusSessions { get; private set; }
    public DateTimeOffset PhaseStartedAt => _phaseStart;

    public event EventHandler<PhaseChange>? PhaseChanged;

    public TimeSpan Remaining => Phase == PomodoroPhase.Idle ? Duration(PomodoroPhase.Focus)
        : IsPaused ? _pausedRemaining
        : Max(TimeSpan.Zero, _phaseEnd - _clock());

    public TimeSpan PhaseDuration => Duration(Phase == PomodoroPhase.Idle ? PomodoroPhase.Focus : Phase);

    public double Progress => 1 - Remaining.TotalSeconds / Math.Max(1, PhaseDuration.TotalSeconds);

    public TimeSpan Duration(PomodoroPhase p) => TimeSpan.FromMinutes(p switch
    {
        PomodoroPhase.ShortBreak => Settings.ShortBreakMinutes,
        PomodoroPhase.LongBreak => Settings.LongBreakMinutes,
        _ => Settings.FocusMinutes,
    });

    public void StartFocus() => Enter(PomodoroPhase.Focus, completed: false);

    public void Pause()
    {
        if (Phase == PomodoroPhase.Idle || IsPaused) return;
        _pausedRemaining = Remaining;
        IsPaused = true;
    }

    public void Resume()
    {
        if (!IsPaused) return;
        _phaseEnd = _clock() + _pausedRemaining;
        IsPaused = false;
    }

    /// <summary>Encerra a fase atual agora (conta como incompleta) e vai para a próxima.</summary>
    public void Skip()
    {
        if (Phase == PomodoroPhase.Idle) return;
        Enter(Next(), completed: false);
    }

    public void Stop() => Enter(PomodoroPhase.Idle, completed: false);

    public void Tick()
    {
        if (Phase == PomodoroPhase.Idle || IsPaused) return;
        if (_clock() < _phaseEnd) return;
        var next = Next(countCurrent: true);
        Enter(next, completed: true);
        if (!Settings.AutoContinue) Pause();
    }

    private PomodoroPhase Next(bool countCurrent = false)
    {
        if (Phase != PomodoroPhase.Focus) return PomodoroPhase.Focus;
        var done = CompletedFocusSessions + (countCurrent ? 1 : 0);
        return done > 0 && done % Math.Max(1, Settings.SessionsBeforeLongBreak) == 0 ? PomodoroPhase.LongBreak : PomodoroPhase.ShortBreak;
    }

    private void Enter(PomodoroPhase phase, bool completed)
    {
        var now = _clock();
        var from = Phase;
        var focusElapsed = from == PomodoroPhase.Focus
            ? Max(TimeSpan.Zero, (IsPaused ? Duration(PomodoroPhase.Focus) - _pausedRemaining : (completed ? Duration(PomodoroPhase.Focus) : now - _phaseStart)))
            : TimeSpan.Zero;
        if (from == PomodoroPhase.Focus && completed) CompletedFocusSessions++;
        if (phase == PomodoroPhase.Idle) CompletedFocusSessions = 0;

        Phase = phase;
        IsPaused = false;
        _phaseStart = now;
        _phaseEnd = now + Duration(phase);
        if (from != phase || completed || phase != PomodoroPhase.Idle)
            PhaseChanged?.Invoke(this, new PhaseChange(from, phase, completed, focusElapsed));
    }

    private static TimeSpan Max(TimeSpan a, TimeSpan b) => a > b ? a : b;
}
