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
    private readonly UpdateService _updates;
    private readonly DispatcherTimer _clock;
    private readonly DispatcherTimer _messageTimer;

    private ThemeCardViewModel? _selected;
    private string _page = "themes";
    private bool _isBusy;
    private string? _message;
    private bool _messageIsError;
    private string _time = "", _date = "";
    private string _baselineInfo = "";

    public MainViewModel(AppPaths paths, ThemeRepository repository, ThemeApplier applier, AppSettings settings, StartupService startup,
        Func<MainViewModel, MixerViewModel> mixer, Func<MainViewModel, FocusViewModel> focus, Func<MainViewModel, IntegrationsViewModel> integrations,
        Func<MainViewModel, AutomationViewModel> automation, UpdateService updates)
    {
        _paths = paths;
        _repository = repository;
        _applier = applier;
        _settings = settings;
        _startup = startup;
        _updates = updates;

        SelectThemeCommand = new RelayCommand(p => { if (p is ThemeCardViewModel t) Selected = t; });
        ApplySelectedCommand = new RelayCommand(async () => await ApplyAsync(Selected), () => Selected != null && !IsBusy);
        RestoreCommand = new RelayCommand(async () => await RestoreAsync(), () => HasBaseline && !IsBusy);
        ReloadThemesCommand = new RelayCommand(() => { LoadThemes(); ShowMessage(Loc.F("{0} ambientes carregados.", Themes.Count)); });
        OpenUserThemesCommand = new RelayCommand(() => Shell.OpenFolder(_paths.UserThemesDirectory));
        OpenBuiltInThemesCommand = new RelayCommand(() => Shell.OpenFolder(_paths.BuiltInThemesDirectory));
        OpenDataCommand = new RelayCommand(() => Shell.OpenFolder(_paths.DataDirectory));
        ToggleWidgetCommand = new RelayCommand(() => ShowWidget = !ShowWidget);
        NavigateCommand = new RelayCommand(p => Page = p as string ?? "themes");
        ImportThemeCommand = new RelayCommand(ImportWithDialog);
        ExportThemeCommand = new RelayCommand(ExportSelected, () => Selected != null);
        NewThemeCommand = new RelayCommand(() => OpenThemeEditor(null));
        EditThemeCommand = new RelayCommand(() => OpenThemeEditor(Selected?.Package), () => Selected != null);
        DeleteThemeCommand = new RelayCommand(DeleteSelected, () => Selected is { Package.IsBuiltIn: false } && !IsBusy);
        FinishWelcomeCommand = new RelayCommand(p => FinishWelcome(p as string));
        ShowWelcomeCommand = new RelayCommand(() => ShowWelcome = true);
        CheckUpdatesCommand = new RelayCommand(async () => await CheckForUpdatesAsync(manual: true), () => !IsCheckingUpdates);
        InstallUpdateCommand = new RelayCommand(async () => await InstallUpdateAsync(), () => AvailableUpdate != null && !IsUpdating);
        OpenUpdatePageCommand = new RelayCommand(() => { if (AvailableUpdate?.PageUrl is { Length: > 0 } u) Shell.OpenUri(u); });
        DismissUpdateCommand = new RelayCommand(() => UpdateDismissed = true);

        _clock = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _clock.Tick += (_, _) => UpdateClock();
        _clock.Start();
        UpdateClock();

        _messageTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(7) };
        _messageTimer.Tick += (_, _) => { _messageTimer.Stop(); Message = null; };

        Mixer = mixer(this);
        Focus = focus(this);
        Integrations = integrations(this);
        Automation = automation(this);
        _showWelcome = !_settings.GetBool("welcome.done", false);

        LoadThemes();
        RefreshStatus();
        RefreshHistory();
    }

    public MixerViewModel Mixer { get; }
    public FocusViewModel Focus { get; }
    public IntegrationsViewModel Integrations { get; }
    public AutomationViewModel Automation { get; }

    public ICommand ToggleWidgetCommand { get; }
    public event EventHandler? WidgetToggled;

    public bool ShowWidget
    {
        get => _settings.GetBool("widget.visible", false);
        set { _settings.SetBool("widget.visible", value); OnPropertyChanged(); WidgetToggled?.Invoke(this, EventArgs.Empty); }
    }

    public bool WidgetTopmost
    {
        get => _settings.GetBool("widget.topmost", true);
        set { _settings.SetBool("widget.topmost", value); OnPropertyChanged(); WidgetToggled?.Invoke(this, EventArgs.Empty); }
    }

    /// <summary>Aplica um tema pelo id, sem perguntar (usado pelo Pomodoro e pelos atalhos).</summary>
    public Task ApplyByIdAsync(string id)
    {
        var t = Themes.FirstOrDefault(x => x.Id == id);
        return t == null ? Task.CompletedTask : ApplyAsync(t, confirm: false);
    }

    /// <summary>Pergunta sim/não ao usuário. Definido pela janela.</summary>
    public Func<string, string, bool> Confirm { get; set; } = (_, _) => true;

    /// <summary>Disparado quando a lista de temas ou o tema ativo muda (para atualizar a bandeja).</summary>
    public event EventHandler? ThemesChanged;

    public ObservableCollection<ThemeCardViewModel> Themes { get; } = new();
    public ObservableCollection<StatusItemViewModel> Status { get; } = new();
    public ObservableCollection<ChangeItemViewModel> History { get; } = new();
    public ObservableCollection<string> ThemeProblems { get; } = new();
    /// <summary>O que está guardado no backup do PC (mostrado em Configurações).</summary>
    public ObservableCollection<string> BackupItems { get; } = new();

    private System.Windows.Media.ImageSource? _originalWallpaper;
    private System.Windows.Media.Brush? _originalAccent;
    public System.Windows.Media.ImageSource? OriginalWallpaper { get => _originalWallpaper; private set => Set(ref _originalWallpaper, value); }
    public System.Windows.Media.Brush? OriginalAccent { get => _originalAccent; private set => Set(ref _originalAccent, value); }
    public ICommand OpenBackupCommand => new RelayCommand(() => Shell.OpenFolder(_paths.BackupDirectory));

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
            OnPropertyChanged(nameof(SelectedIsUserTheme));
            OnPropertyChanged(nameof(EditLabel));
        }
    }

    public ThemeCardViewModel? ActiveTheme => Themes.FirstOrDefault(t => t.IsActive);
    public string ActiveThemeName => ActiveTheme?.Name ?? (HasBaseline ? Loc.T("Tema removido da biblioteca") : Loc.T("Windows original"));
    public bool SelectedIsActive => Selected?.IsActive == true;
    public bool HasBaseline => _applier.HasBaseline;
    public string BaselineInfo { get => _baselineInfo; private set => Set(ref _baselineInfo, value); }
    public bool HasThemeProblems => ThemeProblems.Count > 0;

    public bool IsBusy { get => _isBusy; private set { Set(ref _isBusy, value); CommandManager.InvalidateRequerySuggested(); } }
    public string? Message { get => _message; private set => Set(ref _message, value); }
    public bool MessageIsError { get => _messageIsError; private set => Set(ref _messageIsError, value); }
    public string Time { get => _time; private set => Set(ref _time, value); }
    public string Date { get => _date; private set => Set(ref _date, value); }

    public IReadOnlyList<Choice> LanguageOptions { get; } = new Choice[]
    {
        new("auto", Loc.T("Automático (idioma do Windows)")), new("pt", "Português"), new("en", "English"),
    };

    public Choice Language
    {
        get => LanguageOptions.FirstOrDefault(c => c.Value == (_settings.Get("language") ?? "auto")) ?? LanguageOptions[0];
        set
        {
            if (value == null || value.Value == (_settings.Get("language") ?? "auto")) return;
            _settings.Set("language", value.Value);
            OnPropertyChanged();
            var willBeEnglish = value.Value == "en" || (value.Value == "auto" && !System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName.Equals("pt", StringComparison.OrdinalIgnoreCase));
            ShowMessage(willBeEnglish ? "Restart Atmosphere to switch to English (tray icon → Quit, then open it again)."
                                      : "Reinicie o Atmosphere para usar o português (ícone da bandeja → Sair e abra de novo).");
        }
    }

    /// <summary>Papel de parede animado (efeitos do tema por cima da imagem).</summary>
    public bool AnimatedWallpaper
    {
        get => _settings.GetBool("animation.enabled", true);
        set { _settings.SetBool("animation.enabled", value); OnPropertyChanged(); }
    }

    public bool AnimationPauseOnBattery
    {
        get => _settings.GetBool("animation.pauseOnBattery", true);
        set { _settings.SetBool("animation.pauseOnBattery", value); OnPropertyChanged(); }
    }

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
                ShowMessage(value ? Loc.T("O Atmosphere vai iniciar minimizado na bandeja ao entrar no Windows.") : Loc.T("Início automático desativado."));
            }
            catch (Exception ex) { ShowMessage(Loc.T("Não foi possível alterar o início automático: ") + ex.Message, true); }
            OnPropertyChanged();
        }
    }

    public string Version => Loc.T("Atmosphere v") + (typeof(MainViewModel).Assembly.GetName().Version?.ToString(3) ?? "0.1.0");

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
        Focus?.SetThemes(Themes);
        Automation?.SetThemes(Themes);
        ThemesChanged?.Invoke(this, EventArgs.Empty);
    }

    public async Task ApplyAsync(ThemeCardViewModel? theme, bool confirm = true)
    {
        if (theme == null || IsBusy) return;

        if (confirm && ConfirmBeforeApply)
        {
            var backupNote = HasBaseline
                ? Loc.T("Seu Windows original já tem backup; você pode restaurá-lo a qualquer momento.")
                : Loc.T("Antes de qualquer mudança, o Atmosphere vai salvar um backup do seu papel de parede e das suas cores atuais.");
            if (!Confirm(Loc.F("Aplicar \"{0}\"?", theme.Name),
                    theme.Changes + ".\n\n" + backupNote + "\n\n" + Loc.T("(Você pode desligar esta pergunta em Configurações.)")))
                return;
        }

        IsBusy = true;
        try
        {
            var result = await StaThread.Run(() => _applier.Apply(theme.Package));
            SaveLastResult(result);
            AfterOperation();
            Mixer.ApplyTheme(theme.Package);
            foreach (var i in Integrations.Items) i.Refresh();
            var failed = result.Components.Where(c => c.Status == ComponentStatus.Failed).ToList();
            ShowMessage(failed.Count == 0
                ? Loc.F("{0} aplicado.", theme.Name)
                : Loc.F("{0} aplicado com {1} falha(s): ", theme.Name, failed.Count) + string.Join("; ", failed.Select(f => $"{f.Component}: {Loc.T(f.Message)}")), failed.Count > 0);
        }
        catch (Exception ex)
        {
            // Normalmente: falha ao criar o backup. Nesse caso nada foi alterado.
            Log.Write("Falha ao aplicar tema", ex);
            ShowMessage(Loc.T("Nada foi alterado: não foi possível salvar o backup do estado atual. ") + ex.Message, true);
        }
        finally { IsBusy = false; }
    }

    public async Task RestoreAsync()
    {
        if (IsBusy || !HasBaseline) return;
        if (!Confirm(Loc.T("Restaurar o Windows original?"),
                Loc.T("O papel de parede (a partir da cópia da imagem original), o modo claro/escuro, a cor de destaque, a transparência e os aplicativos (Office, VS Code, navegadores) voltam a ser exatamente como eram antes do primeiro ambiente aplicado pelo Atmosphere.")))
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
                ? Loc.T("Windows restaurado. ") + string.Join(" ", notes)
                : Loc.T("Restauração incompleta (o backup foi mantido para tentar de novo): ") + string.Join("; ", failed.Select(f => $"{f.Component}: {Loc.T(f.Message)}")), failed.Count > 0);
        }
        catch (Exception ex)
        {
            Log.Write("Falha ao restaurar", ex);
            ShowMessage(Loc.T("Falha ao restaurar: ") + ex.Message, true);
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
        RefreshBackupSummary(baseline);
        if (baseline == null)
        {
            BaselineInfo = Loc.T("Nenhuma alteração feita. O Windows está como você deixou.");
            foreach (var c in new[] { Components.Wallpaper, Components.Mode, Components.Accent })
                Status.Add(new StatusItemViewModel(c, Loc.T("Original"), Loc.T("Configuração atual do Windows"), "", false));
            return;
        }

        BaselineInfo = Loc.F("Backup do Windows original salvo em {0}.", baseline.CapturedAt.LocalDateTime.ToString(Loc.English ? "MM/dd/yyyy 'at' HH:mm" : "dd/MM/yyyy 'às' HH:mm"));
        List<ComponentResult>? last = null;
        try { last = _settings.LastResultJson is { } json ? JsonSerializer.Deserialize<List<ComponentResult>>(json) : null; }
        catch { /* ignora formato antigo */ }

        foreach (var c in last ?? new List<ComponentResult>())
        {
            var (state, glyph) = c.Status switch
            {
                ComponentStatus.Applied => (Loc.T("Aplicado"), ""),
                ComponentStatus.Restored => (Loc.T("Restaurado"), ""),
                ComponentStatus.Failed => (Loc.T("Falhou"), ""),
                _ => (Loc.T("Sem alteração"), ""),
            };
            Status.Add(new StatusItemViewModel(c.Component, state, c.Message, glyph, c.Status == ComponentStatus.Failed));
        }
    }

    private void RefreshBackupSummary(SystemSnapshot? b)
    {
        BackupItems.Clear();
        OriginalWallpaper = null;
        OriginalAccent = null;
        if (b == null)
        {
            BackupItems.Add(Loc.T("Ainda não há backup: ele é criado automaticamente antes da primeira mudança no seu PC."));
            return;
        }
        if (b.Wallpaper is { } w)
        {
            var files = w.Monitors.Where(m => m.BackupPath != null && File.Exists(m.BackupPath)).ToList();
            BackupItems.Add(files.Count > 0
                ? Loc.F("Papel de parede: cópia da imagem original de {0} monitor(es) ({1})", w.Monitors.Count, string.Join(", ", w.Monitors.Select(m => Path.GetFileName(m.OriginalPath)).Where(n => n.Length > 0).Distinct()))
                : Loc.T("Papel de parede: cor sólida (sem imagem)"));
            if (w.SlideshowWasActive) BackupItems.Add(Loc.T("Você usava apresentação de slides ou Windows Destaque: reative em Configurações após restaurar."));
            var first = files.FirstOrDefault()?.BackupPath;
            if (first != null)
            {
                try
                {
                    var bmp = new System.Windows.Media.Imaging.BitmapImage();
                    bmp.BeginInit(); bmp.UriSource = new Uri(first); bmp.DecodePixelWidth = 360;
                    bmp.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad; bmp.EndInit(); bmp.Freeze();
                    OriginalWallpaper = bmp;
                }
                catch { }
            }
        }
        if (b.Appearance is { } a)
        {
            string? V(string name) => a.Values.FirstOrDefault(v => v.Name == name && v.Exists)?.Data;
            var light = V("AppsUseLightTheme");
            BackupItems.Add(Loc.F("Modo dos aplicativos: {0} · sistema: {1}", Loc.T(light == "0" ? "escuro" : "claro"), Loc.T(V("SystemUsesLightTheme") == "0" ? "escuro" : "claro")));
            if (int.TryParse(V("AccentColor"), out var abgr))
            {
                var c = Atmosphere.Core.Color.Rgb.FromAbgr(unchecked((uint)abgr));
                var brush = new System.Windows.Media.SolidColorBrush(UiPalette.ToColor(c)); brush.Freeze();
                OriginalAccent = brush;
                BackupItems.Add(Loc.F("Cor de destaque: {0} · transparência {1}", c.ToHex(), Loc.T(V("EnableTransparency") == "0" ? "desligada" : "ligada")));
            }
            else BackupItems.Add(Loc.T("Cor de destaque: automática do Windows"));
        }
        foreach (var id in b.Integrations.Keys)
            BackupItems.Add(Loc.T("Aplicativo: ") + (_applier.Integrations.FirstOrDefault(i => i.Id == id)?.Name ?? id));
    }

    public void RefreshHistory()
    {
        History.Clear();
        var names = Themes.ToDictionary(t => t.Id, t => t.Name);
        foreach (var r in _applier.RecentChanges(200))
            History.Add(new ChangeItemViewModel(r, r.ThemeId != null && names.TryGetValue(r.ThemeId, out var n) ? n : null));
    }

    // ───────────── Atalhos ─────────────

    /// <summary>Aplica o próximo (ou anterior) ambiente da biblioteca, sem perguntar.</summary>
    public async Task CycleThemeAsync(int direction)
    {
        if (Themes.Count == 0 || IsBusy) return;
        var current = ActiveTheme ?? Selected;
        var i = current == null ? -1 : Themes.IndexOf(current);
        var next = Themes[((i + direction) % Themes.Count + Themes.Count) % Themes.Count];
        Selected = next;
        await ApplyAsync(next, confirm: false);
    }

    // ───────────── Importar, exportar, editar ─────────────

    public ICommand ImportThemeCommand { get; }
    public ICommand ExportThemeCommand { get; }
    public ICommand NewThemeCommand { get; }
    public ICommand EditThemeCommand { get; }
    public ICommand DeleteThemeCommand { get; }

    /// <summary>Abre o editor (definido pela janela). Retorna true se o tema foi salvo.</summary>
    public Func<ThemeEditorViewModel, bool> OpenEditor { get; set; } = _ => false;

    public bool SelectedIsUserTheme => Selected is { Package.IsBuiltIn: false };
    public string EditLabel => SelectedIsUserTheme ? Loc.T("Editar") : Loc.T("Personalizar uma cópia");

    private void ImportWithDialog()
    {
        var dlg = new Microsoft.Win32.OpenFileDialog
        {
            Title = Loc.T("Importar tema do Atmosphere"),
            Filter = Loc.T("Tema do Atmosphere (*.atmosphere;*.zip)|*.atmosphere;*.zip"),
        };
        if (dlg.ShowDialog() == true) ImportFile(dlg.FileName);
    }

    /// <summary>Importa um arquivo .atmosphere (também chamado ao abrir o arquivo no Explorer).</summary>
    public void ImportFile(string file)
    {
        if (!File.Exists(file)) { ShowMessage(Loc.T("Arquivo não encontrado: ") + file, true); return; }
        var r = ThemeArchive.Import(file, _paths.UserThemesDirectory, overwrite: false);
        if (!r.Success && r.AlreadyExisted)
        {
            if (!Confirm(Loc.T("Substituir tema?"), Loc.F("Você já tem um tema \"{0}\". Substituir pelo do arquivo?", r.ThemeName))) return;
            r = ThemeArchive.Import(file, _paths.UserThemesDirectory, overwrite: true);
        }
        else if (r.Success && Themes.Any(t => t.Id == r.ThemeId && t.Package.IsBuiltIn))
        {
            // Mesmo id de um tema incluído: o incluído tem prioridade; avisa.
            Log.Write($"Tema importado tem o mesmo id de um incluído: {r.ThemeId}");
        }
        Log.Write("Importar tema: " + r.Message);
        if (!r.Success) { ShowMessage(r.Message, true); return; }
        LoadThemes();
        Selected = Themes.FirstOrDefault(t => t.Id == r.ThemeId && !t.Package.IsBuiltIn) ?? Selected;
        Page = "themes";
        ShowMessage(Loc.T(r.Message) + Loc.T(" Ele já está na sua biblioteca."));
    }

    private void ExportSelected()
    {
        if (Selected == null) return;
        var dlg = new Microsoft.Win32.SaveFileDialog
        {
            Title = Loc.T("Exportar tema"),
            FileName = Selected.Id + ThemeArchive.Extension,
            Filter = Loc.T("Tema do Atmosphere (*.atmosphere)|*.atmosphere"),
        };
        if (dlg.ShowDialog() != true) return;
        try
        {
            ThemeArchive.Export(Selected.Package, dlg.FileName);
            ShowMessage(Loc.F("\"{0}\" exportado. Envie o arquivo para quem quiser; basta abrir com o Atmosphere instalado.", Selected.Name));
        }
        catch (Exception ex) { ShowMessage(Loc.T("Não foi possível exportar: ") + ex.Message, true); }
    }

    private void OpenThemeEditor(ThemePackage? source)
    {
        var editor = new ThemeEditorViewModel(_paths.UserThemesDirectory, Themes.Select(t => t.Id).ToList(), source);
        if (!OpenEditor(editor) || editor.SavedId == null) return;
        LoadThemes();
        Selected = Themes.FirstOrDefault(t => t.Id == editor.SavedId && !t.Package.IsBuiltIn) ?? Selected;
        var active = Selected?.IsActive == true;
        ShowMessage(active ? Loc.T("Tema salvo. Aplique de novo para ver as mudanças no Windows.") : Loc.T("Tema salvo na sua biblioteca."));
    }

    private void DeleteSelected()
    {
        if (Selected is not { Package.IsBuiltIn: false } t) return;
        if (!Confirm(Loc.T("Excluir tema?"), Loc.F("Excluir \"{0}\" da sua biblioteca? A pasta do tema será apagada (o backup do seu Windows não é afetado).", t.Name))) return;
        try
        {
            var root = Path.GetFullPath(_paths.UserThemesDirectory).TrimEnd('\\') + "\\";
            if (!Path.GetFullPath(t.Package.Directory).StartsWith(root, StringComparison.OrdinalIgnoreCase)) return; // só apaga dentro de "Meus temas"
            Directory.Delete(t.Package.Directory, recursive: true);
            Log.Write("Tema excluído: " + t.Id);
            _selected = null;
            LoadThemes();
            ShowMessage(Loc.F("\"{0}\" excluído.", t.Name));
        }
        catch (Exception ex) { ShowMessage(Loc.T("Não foi possível excluir: ") + ex.Message, true); }
    }

    // ───────────── Boas-vindas ─────────────

    private bool _showWelcome;
    public bool ShowWelcome { get => _showWelcome; set => Set(ref _showWelcome, value); }
    public ICommand FinishWelcomeCommand { get; }
    public ICommand ShowWelcomeCommand { get; }

    private async void FinishWelcome(string? themeId)
    {
        _settings.SetBool("welcome.done", true);
        ShowWelcome = false;
        if (themeId != null && Themes.FirstOrDefault(t => t.Id == themeId) is { } t)
        {
            Selected = t;
            await ApplyAsync(t);
        }
    }

    // ───────────── Atualizações ─────────────

    private Atmosphere.Core.Updates.UpdateInfo? _availableUpdate;
    private bool _isCheckingUpdates, _isUpdating, _updateDismissed;
    private double _updateProgress;
    private string _updateStatus = "";

    public ICommand CheckUpdatesCommand { get; }
    public ICommand InstallUpdateCommand { get; }
    public ICommand OpenUpdatePageCommand { get; }
    public ICommand DismissUpdateCommand { get; }

    /// <summary>Pede ao app para fechar (o instalador da atualização assume daqui).</summary>
    public event EventHandler? ExitRequested;

    public bool AutoCheckUpdates { get => _settings.GetBool("updates.auto", true); set { _settings.SetBool("updates.auto", value); OnPropertyChanged(); } }
    public Atmosphere.Core.Updates.UpdateInfo? AvailableUpdate
    {
        get => _availableUpdate;
        private set { Set(ref _availableUpdate, value); OnPropertyChanged(nameof(ShowUpdateBanner)); OnPropertyChanged(nameof(UpdateTitle)); }
    }
    public bool UpdateDismissed { get => _updateDismissed; set { Set(ref _updateDismissed, value); OnPropertyChanged(nameof(ShowUpdateBanner)); } }
    public bool ShowUpdateBanner => AvailableUpdate != null && !UpdateDismissed;
    public string UpdateTitle => AvailableUpdate == null ? "" : Loc.F("Nova versão disponível: {0}", AvailableUpdate.Version.ToString(3));
    public bool IsCheckingUpdates { get => _isCheckingUpdates; private set { Set(ref _isCheckingUpdates, value); CommandManager.InvalidateRequerySuggested(); } }
    public bool IsUpdating { get => _isUpdating; private set { Set(ref _isUpdating, value); CommandManager.InvalidateRequerySuggested(); } }
    public double UpdateProgress { get => _updateProgress; private set => Set(ref _updateProgress, value); }
    public string UpdateStatus { get => _updateStatus; private set => Set(ref _updateStatus, value); }

    /// <summary>Verificação automática: no máximo uma vez a cada 20 horas.</summary>
    public async Task AutoCheckForUpdatesAsync()
    {
        if (!AutoCheckUpdates) return;
        if (DateTimeOffset.TryParse(_settings.Get("updates.lastCheck"), out var last) && DateTimeOffset.Now - last < TimeSpan.FromHours(20)) return;
        await CheckForUpdatesAsync(manual: false);
    }

    public async Task CheckForUpdatesAsync(bool manual)
    {
        if (IsCheckingUpdates) return;
        IsCheckingUpdates = true;
        if (manual) UpdateStatus = Loc.T("Procurando atualizações…");
        try
        {
            var info = await _updates.CheckAsync();
            _settings.Set("updates.lastCheck", DateTimeOffset.Now.ToString("o"));
            AvailableUpdate = info;
            UpdateDismissed = false;
            UpdateStatus = info == null ? Loc.F("Você está na versão mais recente ({0}).", _updates.CurrentVersion.ToString(3)) : UpdateTitle;
            if (info != null) Log.Write("Atualização disponível: " + info.Tag);
        }
        catch (Exception ex)
        {
            Log.Write("Verificar atualizações", ex);
            UpdateStatus = Loc.T("Não foi possível verificar agora (sem internet?).");
            if (manual) ShowMessage(UpdateStatus, true);
        }
        finally { IsCheckingUpdates = false; }
    }

    private async Task InstallUpdateAsync()
    {
        if (AvailableUpdate is not { } info) return;
        if (!Confirm(Loc.T("Atualizar o Atmosphere?"),
                Loc.F("A versão {0} será baixada do GitHub e instalada. O Atmosphere fecha por alguns segundos e abre de novo sozinho. Seus temas, configurações e o backup do Windows são mantidos.", info.Version.ToString(3))))
            return;
        IsUpdating = true;
        try
        {
            UpdateStatus = Loc.T("Baixando atualização…");
            var file = await _updates.DownloadAsync(info, new Progress<double>(p => { UpdateProgress = p; UpdateStatus = Loc.T("Baixando atualização…") + $" {p:P0}"; }));
            UpdateStatus = Loc.T("Instalando…");
            Log.Write("Iniciando instalador da atualização " + info.Tag);
            UpdateService.RunInstaller(file);
            ExitRequested?.Invoke(this, EventArgs.Empty);
        }
        catch (Exception ex)
        {
            Log.Write("Atualização", ex);
            UpdateStatus = ex.Message;
            ShowMessage(Loc.T("A atualização não foi instalada: ") + ex.Message, true);
        }
        finally { IsUpdating = false; }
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
        var d = now.ToString(Loc.English ? "dddd, MMMM d" : "dddd, d 'de' MMMM", Loc.Culture);
        Date = d.Length > 0 ? char.ToUpper(d[0]) + d[1..] : d;
    }

}
