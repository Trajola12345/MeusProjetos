namespace Atmosphere.Core.Scheduling;

/// <summary>Regra de agenda: a partir deste horário, nos dias marcados, usar este ambiente.</summary>
public sealed class ScheduleRule
{
    public string Time { get; set; } = "07:00"; // HH:mm
    public string ThemeId { get; set; } = "";
    /// <summary>Dias da semana (0 = domingo … 6 = sábado). Vazio = todos os dias.</summary>
    public List<int> Days { get; set; } = new();

    public bool TryGetTime(out TimeOnly t) => TimeOnly.TryParseExact(Time, "HH:mm", out t) || TimeOnly.TryParseExact(Time, "H:mm", out t);
    public bool AppliesOn(DayOfWeek d) => Days.Count == 0 || Days.Contains((int)d);
}

/// <summary>
/// Decide qual ambiente a agenda pede agora. A regra vigente é a última cujo horário já passou
/// (olhando até 7 dias para trás). Só dispara quando a regra vigente MUDA, para não brigar com
/// trocas manuais feitas pelo usuário depois.
/// </summary>
public static class ThemeScheduler
{
    public sealed record Due(ScheduleRule Rule, DateTime Since, string Key);

    public static Due? Current(IEnumerable<ScheduleRule> rules, DateTime now)
    {
        var list = rules.Where(r => r.TryGetTime(out _) && !string.IsNullOrWhiteSpace(r.ThemeId)).ToList();
        if (list.Count == 0) return null;
        Due? best = null;
        for (var back = 0; back <= 7; back++)
        {
            var day = now.Date.AddDays(-back);
            foreach (var r in list)
            {
                if (!r.AppliesOn(day.DayOfWeek)) continue;
                r.TryGetTime(out var t);
                var at = day + t.ToTimeSpan();
                if (at > now) continue;
                if (best == null || at > best.Since) best = new Due(r, at, $"{at:yyyy-MM-dd HH:mm}|{r.ThemeId}");
            }
            if (best != null) return best;
        }
        return best;
    }

    /// <summary>Retorna a regra a aplicar agora, ou null se nada mudou desde <paramref name="lastFiredKey"/>.</summary>
    public static Due? ToFire(IEnumerable<ScheduleRule> rules, DateTime now, string? lastFiredKey)
    {
        var due = Current(rules, now);
        return due == null || due.Key == lastFiredKey ? null : due;
    }
}
