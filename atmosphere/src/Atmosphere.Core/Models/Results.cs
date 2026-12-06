namespace Atmosphere.Core.Models;

public enum ComponentStatus { Applied, Restored, Skipped, Failed }

public sealed record ComponentResult(string Component, ComponentStatus Status, string Message);

public sealed class OperationResult
{
    public OperationResult(string operation, string? themeId, IReadOnlyList<ComponentResult> components)
    {
        Operation = operation;
        ThemeId = themeId;
        Components = components;
    }

    public string Operation { get; }
    public string? ThemeId { get; }
    public DateTimeOffset At { get; init; } = DateTimeOffset.Now;
    public IReadOnlyList<ComponentResult> Components { get; }
    public bool AnyFailed => Components.Any(c => c.Status == ComponentStatus.Failed);
}

public sealed class ChangeRecord
{
    public long Id { get; set; }
    public DateTimeOffset At { get; set; } = DateTimeOffset.Now;
    public string Operation { get; set; } = "";
    public string? ThemeId { get; set; }
    public string Component { get; set; } = "";
    public bool Success { get; set; }
    public string Message { get; set; } = "";
}

public static class Components
{
    public const string Wallpaper = "Papel de parede";
    public const string Mode = "Modo claro/escuro";
    public const string Accent = "Cor de destaque";
}

/// <summary>Um bloco de foco do Pomodoro (completo ou interrompido).</summary>
public sealed class FocusSession
{
    public long Id { get; set; }
    public DateTimeOffset StartedAt { get; set; }
    public int Seconds { get; set; }
    public bool Completed { get; set; }
    public string? ThemeId { get; set; }
    /// <summary>Tarefa em que a pessoa estava trabalhando (opcional).</summary>
    public long? TaskId { get; set; }
}
