using Atmosphere.Core.Models;

namespace Atmosphere.Core.Focus;

public sealed record DayTotal(DateOnly Day, double Minutes);

/// <summary>Resumo das sessões de foco: hoje, semana, sequência de dias e últimos 7 dias.</summary>
public sealed class FocusStatistics
{
    public double TodayMinutes { get; init; }
    public double WeekMinutes { get; init; }
    public int CompletedToday { get; init; }
    public int StreakDays { get; init; }
    public IReadOnlyList<DayTotal> Last7Days { get; init; } = Array.Empty<DayTotal>();

    public static FocusStatistics From(IEnumerable<FocusSession> sessions, DateTime now)
    {
        var list = sessions.ToList();
        var today = DateOnly.FromDateTime(now);
        var byDay = list.GroupBy(s => DateOnly.FromDateTime(s.StartedAt.LocalDateTime))
                        .ToDictionary(g => g.Key, g => g.Sum(s => s.Seconds) / 60.0);
        // Semana começando na segunda-feira.
        var offset = ((int)now.DayOfWeek + 6) % 7;
        var monday = today.AddDays(-offset);

        var streak = 0;
        var d = byDay.ContainsKey(today) ? today : today.AddDays(-1);
        while (byDay.TryGetValue(d, out var m) && m >= 1) { streak++; d = d.AddDays(-1); }

        return new FocusStatistics
        {
            TodayMinutes = byDay.GetValueOrDefault(today),
            WeekMinutes = byDay.Where(kv => kv.Key >= monday && kv.Key <= today).Sum(kv => kv.Value),
            CompletedToday = list.Count(s => s.Completed && DateOnly.FromDateTime(s.StartedAt.LocalDateTime) == today),
            StreakDays = streak,
            Last7Days = Enumerable.Range(0, 7).Select(i => today.AddDays(i - 6)).Select(day => new DayTotal(day, byDay.GetValueOrDefault(day))).ToList(),
        };
    }
}
