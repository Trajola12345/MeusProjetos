using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Text.Json;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using Atmosphere.App.Services;
using Atmosphere.Core.Models;
using Atmosphere.Core.Services;
using Atmosphere.Core.Themes;
using Atmosphere.Windows;

namespace Atmosphere.App.ViewModels;

public sealed class MainViewModel : ObservableObject
{
    private readonly AppPaths _paths;
    private readonly ThemeRepository _repository;
    private readonly ThemeApplier _applier;
    private readonly AppSettings _settings;
    private readonly StartupService _startup;
    private readonly DispatcherTimer _clock;
    private readonly DispatcherTimer _messageTimer;

    private ThemeCardViewModel? _selected;
    private string _page = "themes";
    private bool _isBusy;
    private string? _message;
    private bool _messageIsError;
    private string _time = "", _date = "";
    private string _baselineInfo = "";

    public MainViewModel(AppPaths paths, ThemeRepository repository, ThemeApplier applier, AppSettings settings, StartupService startup)
    {
        _paths = paths;
        _repository = repository;
        _applier = applier;
        _settings = settings;
        _startup = startup;

        SelectThemeCommand = new RelayCommand(p => { if (p is ThemeCardViewModel t) Selected = t; });
        ApplySelectedCommand = new RelayCommand(async () => await ApplyAsync(Selected), () => Selected != null && !IsBusy);
        RestoreCommand = new RelayCommand(async () => await RestoreAsync(), () => HasBaseline && !IsBusy);
        ReloadThemesCommand = new RelayCommand(() => { LoadThemes(); ShowMessage($"{Themes.Count} ambientes carregados."); });
        OpenUserThemesCommand = new RelayCommand(() => OpenFolder(_paths.UserThemesDirectory));
        OpenBuiltInThemesCommand = new RelayCommand(() => OpenFolder(_paths.BuiltInThemesDirectory));
        OpenDataCommand = new RelayCommand(() => OpenFolder(_paths.DataDirectory));
        NavigateCommand = new RelayCommand(p => Page = p as string ?? "themes");

        _clock = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _clock.Tick += (_, _) => UpdateClock();
        _clock.Start();
        UpdateClock();

        _messageTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(7) };
        _messageTimer.Tick += (_, _) => { _messageTimer.Stop(); Message = null; };

        LoadThemes();
        RefreshStatus();
        RefreshHistory();
    }

    /// <summary>Pergunta sim/não ao usuário. Definido pela janela.</summary>
    public Func<string, string, bool> Confirm { get; set; } = (_, _) => true;

    /// <summary>Disparado quando a lista de temas ou o tema ativo muda (para atualizar a bandeja).</summary>
    public event EventHandler? ThemesChanged;

    public ObservableCollection<ThemeCardViewModel> Themes { get; } = new();
    public ObservableCollection<StatusItemViewModel> Status { get; } = new();
    public ObservableCollection<ChangeItemViewModel> History { get; } = new();
    public ObservableCollection<string> ThemeProblems { get; } = new();

    public ICommand SelectThemeCommand { get; }
    public ICommand ApplySelectedCommand { get; }
    public ICommand RestoreCommand { get; }
    public ICommand ReloadThemesCommand { get; }
    public ICommand OpenUserThemesCommand { get; }
    public ICommand OpenBuiltInThemesCommand { get; }
    public ICommand OpenDataCommand { get; }
    public ICommand NavigateCommand { get; }

    public string Page { get => _page; set { if (Set(ref _page, value) && value == "history") RefreshHistory(); } }

    public ThemeCardViewModel? Selected
    {
        get => _selected;
        set
        {
            if (_selected != null) _selected.IsSelected = false;
            if (!Set(ref _selected, value) || value == null) return;
            value.IsSelected = true;
            _settings.LastSelectedThemeId = value.Id;
            UiPalette.Apply(Application.Current.Resources, value.Package.Manifest.Palette);
            OnPropertyChanged(nameof(SelectedIsActive));
        }
    }

    public ThemeCardViewModel? ActiveTheme => Themes.FirstOrDefault(t => t.IsActive);
    public string ActiveThemeName => ActiveTheme?.Name ?? (HasBaseline ? "Tema removido da biblioteca" : "Windows original");
    public bool SelectedIsActive => Selected?.IsActive == true;
    public bool HasBaseline => _applier.HasBaseline;
    public string BaselineInfo { get => _baselineInfo; private set => Set(ref _baselineInfo, value); }
    public bool HasThemeProblems => ThemeProblems.Count > 0;

    public bool IsBusy { get => _isBusy; private set { Set(ref _isBusy, value); CommandManager.InvalidateRequerySuggested(); } }
    public string? Message { get => _message; private set => Set(ref _message, value); }
    public bool MessageIsError { get => _messageIsError; private set => Set(ref _messageIsError, value); }
    public string Time { get => _time; private set => Set(ref _time, value); }
    public string Date { get => _date; private set => Set(ref _date, value); }

    public bool ConfirmBeforeApply { get => _settings.ConfirmBeforeApply; set { _settings.ConfirmBeforeApply = value; OnPropertyChanged(); } }
    public bool CloseToTray { get => _settings.CloseToTray; set { _settings.CloseToTray = value; OnPropertyChanged(); } }

    public bool StartWithWindows
    {
        get => _startup.IsEnabled();
        set
        {
            try
            {
                if (value) _startup.Enable(Environment.ProcessPath ?? Path.Combine(AppContext.BaseDirectory, "Atmosphere.exe"));
                else _startup.Disable();
                ShowMessage(value ? "O Atmosphere vai iniciar minimizado na bandeja ao entrar no Windows." : "Início automático desativado.");
            }
            catch (Exception ex) { ShowMessage("Não foi possível alterar o início automático: " + ex.Message, true); }
            OnPropertyChanged();
        }
    }

    public string Version => "Fase 1 · v" + (typeof(MainViewModel).Assembly.GetName().Version?.ToString(3) ?? "0.1.0");

    public void LoadThemes()
    {
        var result = _repository.LoadAll(new[]
        {
            new ThemeSource(_paths.BuiltInThemesDirectory, true),
            new ThemeSource(_paths.UserThemesDirectory, false),
        });

        var previous = Selected?.Id ?? _settings.LastSelectedThemeId;
        Themes.Clear();
        foreach (var t in result.Themes) Themes.Add(new ThemeCardViewModel(t));

        ThemeProblems.Clear();
        foreach (var p in result.Problems) { ThemeProblems.Add(p); Log.Write("Tema inválido: " + p); }
        OnPropertyChanged(nameof(HasThemeProblems));

        MarkActive();
        _selected = null;
        Selected = Themes.FirstOrDefault(t => t.Id == previous) ?? ActiveTheme ?? Themes.FirstOrDefault();
        ThemesChanged?.Invoke(this, EventArgs.Empty);
    }

    public async Task ApplyAsync(ThemeCardViewModel? theme)
    {
        if (theme == null || IsBusy) return;

        if (ConfirmBeforeApply)
        {
            var backupNote = HasBaseline
                ? "Seu Windows original já tem backup; você pode restaurá-lo a qualquer momento."
                : "Antes de qualquer mudança, o Atmosphere vai salvar um backup do seu papel de parede e das suas cores atuais.";
            if (!Confirm($"Aplicar \"{theme.Name}\"?",
                    $"{theme.Changes}.\n\n{backupNote}\n\n(Você pode desligar esta pergunta em Configurações.)"))
                return;
        }

        IsBusy = true;
        try
        {
            var result = await StaThread.Run(() => _applier.Apply(theme.Package));
            SaveLastResult(result);
            AfterOperation();
            var failed = result.Components.Where(c => c.Status == ComponentStatus.Failed).ToList();
            ShowMessage(failed.Count == 0
                ? $"{theme.Name} aplicado."
                : $"{theme.Name} aplicado com {failed.Count} falha(s): " + string.Join("; ", failed.Select(f => $"{f.Component}: {f.Message}")), failed.Count > 0);
        }
        catch (Exception ex)
        {
            // Normalmente: falha ao criar o backup. Nesse caso nada foi alterado.
            Log.Write("Falha ao aplicar tema", ex);
            ShowMessage("Nada foi alterado: não foi possível salvar o backup do estado atual. " + ex.Message, true);
        }
        finally { IsBusy = false; }
    }

    public async Task RestoreAsync()
    {
        if (IsBusy || !HasBaseline) return;
        if (!Confirm("Restaurar o Windows original?",
                "O papel de parede, o modo claro/escuro, a cor de destaque e a transparência voltam a ser exatamente como eram antes do primeiro tema aplicado pelo Atmosphere."))
            return;

        IsBusy = true;
        try
        {
            var result = await StaThread.Run(() => _applier.Restore());
            SaveLastResult(result);
            AfterOperation();
            var failed = result.Components.Where(c => c.Status == ComponentStatus.Failed).ToList();
            var notes = result.Components.Where(c => c.Message.Contains("Reative")).Select(c => c.Message);
            ShowMessage(failed.Count == 0
                ? "Windows restaurado. " + string.Join(" ", notes)
                : "Restauração incompleta (o backup foi mantido para tentar de novo): " + string.Join("; ", failed.Select(f => $"{f.Component}: {f.Message}")), failed.Count > 0);
        }
        catch (Exception ex)
        {
            Log.Write("Falha ao restaurar", ex);
            ShowMessage("Falha ao restaurar: " + ex.Message, true);
        }
        finally { IsBusy = false; }
    }

    private void AfterOperation()
    {
        MarkActive();
        RefreshStatus();
        RefreshHistory();
        ThemesChanged?.Invoke(this, EventArgs.Empty);
    }

    private void MarkActive()
    {
        var active = _applier.ActiveThemeId;
        foreach (var t in Themes) t.IsActive = t.Id == active;
        OnPropertyChanged(nameof(ActiveTheme));
        OnPropertyChanged(nameof(ActiveThemeName));
        OnPropertyChanged(nameof(SelectedIsActive));
        OnPropertyChanged(nameof(HasBaseline));
    }

    private void SaveLastResult(OperationResult r)
    {
        try { _settings.LastResultJson = JsonSerializer.Serialize(r.Components); }
        catch (Exception ex) { Log.Write("Falha ao salvar resultado", ex); }
    }

    public void RefreshStatus()
    {
        Status.Clear();
        var baseline = _applier.CurrentBaseline();
        if (baseline == null)
        {
            BaselineInfo = "Nenhuma alteração feita. O Windows está como você deixou.";
            foreach (var c in new[] { Components.Wallpaper, Components.Mode, Components.Accent })
                Status.Add(new StatusItemViewModel(c, "Original", "Configuração atual do Windows", "", false));
            return;
        }

        BaselineInfo = $"Backup do Windows original salvo em {baseline.CapturedAt.LocalDateTime:dd/MM/yyyy 'às' HH:mm}.";
        List<ComponentResult>? last = null;
        try { last = _settings.LastResultJson is { } json ? JsonSerializer.Deserialize<List<ComponentResult>>(json) : null; }
        catch { /* ignora formato antigo */ }

        foreach (var c in last ?? new List<ComponentResult>())
        {
            var (state, glyph) = c.Status switch
            {
                ComponentStatus.Applied => ("Aplicado", ""),
                ComponentStatus.Restored => ("Restaurado", ""),
                ComponentStatus.Failed => ("Falhou", ""),
                _ => ("Sem alteração", ""),
            };
            Status.Add(new StatusItemViewModel(c.Component, state, c.Message, glyph, c.Status == ComponentStatus.Failed));
        }
    }

    public void RefreshHistory()
    {
        History.Clear();
        var names = Themes.ToDictionary(t => t.Id, t => t.Name);
        foreach (var r in _applier.RecentChanges(200))
            History.Add(new ChangeItemViewModel(r, r.ThemeId != null && names.TryGetValue(r.ThemeId, out var n) ? n : null));
    }

    public void ShowMessage(string text, bool isError = false)
    {
        MessageIsError = isError;
        Message = text;
        _messageTimer.Stop();
        _messageTimer.Interval = TimeSpan.FromSeconds(isError ? 15 : 7);
        _messageTimer.Start();
    }

    private void UpdateClock()
    {
        var now = DateTime.Now;
        Time = now.ToString("HH:mm");
        var d = now.ToString("dddd, d 'de' MMMM");
        Date = d.Length > 0 ? char.ToUpper(d[0]) + d[1..] : d;
    }

    private void OpenFolder(string path)
    {
        try
        {
            Directory.CreateDirectory(path);
            Process.Start(new ProcessStartInfo("explorer.exe", $"\"{path}\"") { UseShellExecute = true });
        }
        catch (Exception ex) { ShowMessage("Não foi possível abrir a pasta: " + ex.Message, true); }
    }
}
