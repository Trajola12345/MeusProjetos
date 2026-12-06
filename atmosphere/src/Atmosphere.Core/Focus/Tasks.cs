namespace Atmosphere.Core.Focus;

/// <summary>Tarefa do dia. Tarefas abertas continuam na lista nos dias seguintes até serem concluídas.</summary>
public sealed class TaskItem
{
    public long Id { get; set; }
    public string Title { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.Now;
    public DateTimeOffset? DoneAt { get; set; }
    /// <summary>Quantos Pomodoros a pessoa acha que vai precisar.</summary>
    public int Estimate { get; set; } = 1;
    /// <summary>Pomodoros de foco concluídos nesta tarefa.</summary>
    public int Pomodoros { get; set; }
    public int SortOrder { get; set; }
    public bool Done => DoneAt != null;
}
