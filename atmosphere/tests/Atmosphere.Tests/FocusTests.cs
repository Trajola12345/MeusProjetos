using Atmosphere.Core.Focus;
using Atmosphere.Core.Models;

namespace Atmosphere.Tests;

public class FocusTests
{
    private DateTimeOffset _now = new(2026, 12, 7, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Pomodoro_cycles_focus_short_breaks_and_long_break()
    {
        var t = new PomodoroTimer(new PomodoroSettings { FocusMinutes = 25, ShortBreakMinutes = 5, LongBreakMinutes = 15, SessionsBeforeLongBreak = 2 }, () => _now);
        var changes = new List<PhaseChange>();
        t.PhaseChanged += (_, c) => changes.Add(c);

        t.StartFocus();
        Assert.Equal(PomodoroPhase.Focus, t.Phase);
        Assert.Equal(TimeSpan.FromMinutes(25), t.Remaining);

        _now += TimeSpan.FromMinutes(25); t.Tick();
        Assert.Equal(PomodoroPhase.ShortBreak, t.Phase);
        Assert.True(changes[^1].Completed);
        Assert.Equal(TimeSpan.FromMinutes(25), changes[^1].FocusElapsed);

        _now += TimeSpan.FromMinutes(5); t.Tick();
        Assert.Equal(PomodoroPhase.Focus, t.Phase);
        _now += TimeSpan.FromMinutes(25); t.Tick();
        Assert.Equal(PomodoroPhase.LongBreak, t.Phase);
        Assert.Equal(2, t.CompletedFocusSessions);
    }

    [Fact]
    public void Pause_freezes_remaining_time()
    {
        var t = new PomodoroTimer(new PomodoroSettings(), () => _now);
        t.StartFocus();
        _now += TimeSpan.FromMinutes(10);
        t.Pause();
        _now += TimeSpan.FromHours(1);
        t.Tick();
        Assert.Equal(PomodoroPhase.Focus, t.Phase);
        Assert.Equal(TimeSpan.FromMinutes(15), t.Remaining);
        t.Resume();
        _now += TimeSpan.FromMinutes(15); t.Tick();
        Assert.Equal(PomodoroPhase.ShortBreak, t.Phase);
    }

    [Fact]
    public void Skipping_focus_reports_partial_time()
    {
        var t = new PomodoroTimer(new PomodoroSettings(), () => _now);
        PhaseChange? last = null;
        t.PhaseChanged += (_, c) => last = c;
        t.StartFocus();
        _now += TimeSpan.FromMinutes(7);
        t.Skip();
        Assert.False(last!.Completed);
        Assert.Equal(TimeSpan.FromMinutes(7), last.FocusElapsed);
        Assert.Equal(0, t.CompletedFocusSessions);
    }

    [Fact]
    public void Statistics_sum_today_week_and_streak()
    {
        var now = new DateTime(2026, 12, 9, 18, 0, 0); // quarta-feira
        FocusSession S(DateTime d, int min) => new() { StartedAt = new DateTimeOffset(d), Seconds = min * 60, Completed = true };
        var stats = FocusStatistics.From(new[]
        {
            S(now.AddHours(-2), 25), S(now.AddHours(-1), 25),
            S(now.AddDays(-1), 50),
            S(now.AddDays(-2), 25),
            S(now.AddDays(-4), 25), // domingo anterior: fora da semana e quebra a sequência
        }, now);
        Assert.Equal(50, stats.TodayMinutes);
        Assert.Equal(125, stats.WeekMinutes);
        Assert.Equal(3, stats.StreakDays);
        Assert.Equal(2, stats.CompletedToday);
        Assert.Equal(7, stats.Last7Days.Count);
        Assert.Equal(50, stats.Last7Days[^1].Minutes);
    }
}
