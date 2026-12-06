using Atmosphere.Core.Models;

namespace Atmosphere.Core.Focus;

public sealed record AchievementDefinition(string Id, string Glyph, string Title, string Description, string TitleEn, string DescriptionEn);

public sealed record AchievementProgress(AchievementDefinition Definition, bool Unlocked, double Progress, string ProgressText);

/// <summary>
/// Metas e conquistas calculadas só a partir do histórico local (sessões de foco e tarefas).
/// Nada é enviado para fora do computador.
/// </summary>
public static class Achievements
{
    public sealed record Input(IReadOnlyList<FocusSession> AllSessions, int DoneTasks, double DailyGoalMinutes, DateTime Now);

    private sealed record Rule(AchievementDefinition Def, Func<Facts, (double Value, double Target)> Measure);

    private sealed record Facts(int Completed, double TotalHours, int BestStreak, int CurrentStreak, int MaxSessionsInADay,
        bool EarlyBird, bool NightOwl, int DoneTasks, int GoalDays, int Themes);

    private static readonly Rule[] Rules =
    {
        R("first-focus", "", "Primeiro passo", "Conclua seu primeiro Pomodoro.", "First step", "Finish your first Pomodoro.", f => (f.Completed, 1)),
        R("sessions-10", "", "Pegando o ritmo", "Conclua 10 Pomodoros.", "Getting the rhythm", "Finish 10 Pomodoros.", f => (f.Completed, 10)),
        R("sessions-50", "", "Concentrado", "Conclua 50 Pomodoros.", "Focused", "Finish 50 Pomodoros.", f => (f.Completed, 50)),
        R("sessions-100", "", "Cem Pomodoros", "Conclua 100 Pomodoros.", "One hundred", "Finish 100 Pomodoros.", f => (f.Completed, 100)),
        R("hours-10", "", "10 horas de foco", "Some 10 horas de foco no total.", "10 hours of focus", "Reach 10 hours of focus in total.", f => (f.TotalHours, 10)),
        R("hours-50", "", "50 horas de foco", "Some 50 horas de foco no total.", "50 hours of focus", "Reach 50 hours of focus in total.", f => (f.TotalHours, 50)),
        R("streak-3", "", "Três dias seguidos", "Estude 3 dias seguidos.", "Three in a row", "Focus 3 days in a row.", f => (f.BestStreak, 3)),
        R("streak-7", "", "Uma semana inteira", "Estude 7 dias seguidos.", "A whole week", "Focus 7 days in a row.", f => (f.BestStreak, 7)),
        R("streak-30", "", "Um mês sem parar", "Estude 30 dias seguidos.", "A month strong", "Focus 30 days in a row.", f => (f.BestStreak, 30)),
        R("marathon", "", "Maratona", "Conclua 8 Pomodoros no mesmo dia.", "Marathon", "Finish 8 Pomodoros in a single day.", f => (f.MaxSessionsInADay, 8)),
        R("goal-1", "", "Meta batida", "Alcance a sua meta diária de foco.", "Goal reached", "Reach your daily focus goal.", f => (f.GoalDays, 1)),
        R("goal-10", "", "Constância", "Alcance a meta diária em 10 dias.", "Consistency", "Reach your daily goal on 10 days.", f => (f.GoalDays, 10)),
        R("early-bird", "", "Madrugador", "Conclua um Pomodoro antes das 8h.", "Early bird", "Finish a Pomodoro before 8 AM.", f => (f.EarlyBird ? 1 : 0, 1)),
        R("night-owl", "", "Coruja", "Conclua um Pomodoro depois das 22h.", "Night owl", "Finish a Pomodoro after 10 PM.", f => (f.NightOwl ? 1 : 0, 1)),
        R("tasks-10", "", "Lista em dia", "Conclua 10 tarefas.", "Getting things done", "Complete 10 tasks.", f => (f.DoneTasks, 10)),
        R("tasks-50", "", "Imparável", "Conclua 50 tarefas.", "Unstoppable", "Complete 50 tasks.", f => (f.DoneTasks, 50)),
        R("explorer", "", "Explorador de ambientes", "Faça Pomodoros em 5 ambientes diferentes.", "Explorer", "Focus in 5 different themes.", f => (f.Themes, 5)),
    };

    public static IReadOnlyList<AchievementDefinition> All { get; } = Rules.Select(r => r.Def).ToList();

    private static Rule R(string id, string glyph, string t, string d, string te, string de, Func<Facts, (double, double)> m) =>
        new(new AchievementDefinition(id, glyph, t, d, te, de), m);

    public static IReadOnlyList<AchievementProgress> Evaluate(Input input)
    {
        var f = ComputeFacts(input);
        return Rules.Select(r =>
        {
            var (v, target) = r.Measure(f);
            var p = Math.Clamp(v / target, 0, 1);
            var text = target <= 1 ? (p >= 1 ? "✓" : "") : $"{Math.Min(Math.Floor(v), target):0}/{target:0}";
            return new AchievementProgress(r.Def, p >= 1, p, text);
        }).ToList();
    }

    /// <summary>Dias seguidos em que a meta diária foi cumprida (terminando hoje ou ontem).</summary>
    public static int GoalStreak(Input input)
    {
        var byDay = ByDay(input.AllSessions);
        var today = DateOnly.FromDateTime(input.Now);
        var d = byDay.GetValueOrDefault(today) >= input.DailyGoalMinutes ? today : today.AddDays(-1);
        var n = 0;
        while (byDay.GetValueOrDefault(d) >= input.DailyGoalMinutes) { n++; d = d.AddDays(-1); }
        return n;
    }

    private static Dictionary<DateOnly, double> ByDay(IEnumerable<FocusSession> s) =>
        s.GroupBy(x => DateOnly.FromDateTime(x.StartedAt.LocalDateTime)).ToDictionary(g => g.Key, g => g.Sum(x => x.Seconds) / 60.0);

    private static Facts ComputeFacts(Input input)
    {
        var s = input.AllSessions;
        var completed = s.Where(x => x.Completed).ToList();
        var byDay = ByDay(s);
        var days = byDay.Where(kv => kv.Value >= 1).Select(kv => kv.Key).OrderBy(d => d).ToList();
        int best = 0, run = 0;
        DateOnly? prev = null;
        foreach (var d in days)
        {
            run = prev != null && d == prev.Value.AddDays(1) ? run + 1 : 1;
            best = Math.Max(best, run);
            prev = d;
        }
        var stats = FocusStatistics.From(s, input.Now);
        return new Facts(
            completed.Count,
            s.Sum(x => x.Seconds) / 3600.0,
            Math.Max(best, stats.StreakDays),
            stats.StreakDays,
            completed.GroupBy(x => DateOnly.FromDateTime(x.StartedAt.LocalDateTime)).Select(g => g.Count()).DefaultIfEmpty(0).Max(),
            completed.Any(x => x.StartedAt.LocalDateTime.AddSeconds(x.Seconds).Hour < 8),
            completed.Any(x => x.StartedAt.LocalDateTime.AddSeconds(x.Seconds).Hour >= 22),
            input.DoneTasks,
            byDay.Count(kv => kv.Value >= input.DailyGoalMinutes),
            completed.Select(x => x.ThemeId).Where(t => t != null).Distinct().Count());
    }
}
