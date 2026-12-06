using System.Text.Json;
using System.Windows;
using System.Windows.Threading;
using Atmosphere.App.Services;
using Atmosphere.App.ViewModels;
using Atmosphere.Core.Abstractions;
using Atmosphere.Core.Models;
using Atmosphere.Core.Services;
using Atmosphere.Core.Themes;
using Atmosphere.Data;
using Atmosphere.Windows;
using Atmosphere.Windows.Audio;
using Atmosphere.Windows.Integrations;

namespace Atmosphere.App;

/// <summary>
/// Argumentos aceitos:
///   --minimized        inicia na bandeja (usado pelo início automático)
///   arquivo.atmosphere importa o tema
///   --quit             fecha a instância aberta (usado pelo instalador)
///   --uninstall        restaura o Windows original e desliga o início automático (usado pelo desinstalador)
/// </summary>
public partial class App : Application
{
    private SingleInstance? _instance;
    private TrayIcon? _tray;
    private MainWindow? _window;
    private MainViewModel? _vm;
    private AudioEngine? _audio;
    private RadioPlayer? _radio;
    private AnimatedWallpaper? _wall;
    private MicrophoneMonitor? _mic;
    private WidgetWindow? _widget;
    private HotkeyService? _hotkeys;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        var args = e.Args;
        bool Has(string flag) => args.Any(a => string.Equals(a, flag, StringComparison.OrdinalIgnoreCase));

        var paths = new AppPaths();
        Log.Init(paths.LogDirectory);

        _instance = new SingleInstance(paths.DataDirectory);
        if (!_instance.IsFirst)
        {
            // Já está rodando: passa o pedido (abrir arquivo, fechar...) para a instância aberta.
            if (!Has("--uninstall")) _instance.SignalFirstInstance(args.Where(a => !a.Equals("--minimized", StringComparison.OrdinalIgnoreCase)));
            Shutdown(Has("--uninstall") ? 2 : 0);
            return;
        }
        if (Has("--quit")) { Shutdown(); return; } // nada aberto para fechar
        if (Has("--uninstall")) { Shutdown(RunUninstallCleanup(paths)); return; }

        Log.Write("Atmosphere iniciado.");
        DispatcherUnhandledException += OnUnhandled;

        try
        {
            var store = new SqliteStateStore(paths.DatabasePath);
            var settings = new AppSettings(store);
            Loc.Init(settings.Get("language"));
            FocusViewModel.English = Loc.English;
            var integrations = CreateIntegrations(paths);
            var applier = new ThemeApplier(new WallpaperService(), new AppearanceService(), store, paths.BackupDirectory,
                integrations, settings.IntegrationEnabled);

            _audio = new AudioEngine();
            _radio = new RadioPlayer();
            _mic = new MicrophoneMonitor();
            _hotkeys = new HotkeyService();

            UiPalette.Initialize(Resources);
            _vm = new MainViewModel(paths, new ThemeRepository(), applier, settings, new StartupService(),
                vm => new MixerViewModel(_audio, _mic, settings, paths, _radio),
                vm => new FocusViewModel(settings, store, new FocusModeService(), vm.Mixer, vm.ApplyByIdAsync, () => applier.ActiveThemeId),
                vm => new IntegrationsViewModel(integrations, settings, (m, err) => vm.ShowMessage(m, err)),
                vm => new AutomationViewModel(settings, _hotkeys, vm.ApplyByIdAsync,
                    () => vm.Focus.IsActive && (vm.Focus.FocusTheme?.Id != null || vm.Focus.BreakTheme?.Id != null),
                    (m, err) => vm.ShowMessage(m, err)),
                new UpdateService());
            _vm.WidgetToggled += (_, _) => UpdateWidget(settings);
            _vm.ExitRequested += (_, _) => ExitApp();
            BindHotkeys(_hotkeys, _vm);

            _window = new MainWindow(_vm);
            _window.HiddenToTray += (_, _) =>
            {
                if (settings.TrayHintShown) return;
                settings.TrayHintShown = true;
                _tray?.ShowHint(Loc.T("O Atmosphere continua aqui"), Loc.T("Clique no ícone para abrir ou trocar de ambiente. Para sair, use o menu do ícone."));
            };

            _tray = new TrayIcon(_vm, ShowMainWindow, ExitApp);
            _wall = new AnimatedWallpaper { ThemeLookup = id => _vm.Themes.FirstOrDefault(t => t.Id == id)?.Package };
            _vm.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName is nameof(MainViewModel.ActiveTheme) or nameof(MainViewModel.AnimatedWallpaper) or nameof(MainViewModel.AnimationPauseOnBattery))
                    UpdateAnimatedWallpaper();
            };
            UpdateAnimatedWallpaper();
            _vm.Focus.AchievementUnlocked += (_, title) =>
            {
                _vm.ShowMessage(Loc.T("Nova conquista: ") + title + " 🏅");
                _tray?.ShowHint(Loc.T("Nova conquista!"), title);
            };
            _instance.ListenForActivation(a => Dispatcher.BeginInvoke(() => HandleArgs(a)));

            if (!Has("--minimized")) ShowMainWindow();
            UpdateWidget(settings);
            HandleArgs(args.Where(a => !a.StartsWith("--")).ToList());

            // Procura atualização alguns segundos depois de abrir, sem atrapalhar a inicialização.
            var updateTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(15) };
            updateTimer.Tick += async (_, _) =>
            {
                updateTimer.Interval = TimeSpan.FromHours(6);
                await _vm.AutoCheckForUpdatesAsync();
            };
            updateTimer.Start();
        }
        catch (Exception ex)
        {
            Log.Write("Falha na inicialização", ex);
            MessageBox.Show(Loc.T("O Atmosphere não conseguiu iniciar:\n\n") + ex.Message + Loc.F("\n\nDetalhes em {0}", paths.LogDirectory),
                "Atmosphere", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
        }
    }

    private static IAppIntegration[] CreateIntegrations(AppPaths paths) => new IAppIntegration[]
    {
        new OfficeIntegration(),
        new BrowserThemeIntegration(paths.DataDirectory) { Language = Loc.English ? "en" : "pt", DisplayName = p => Loc.ThemeText(p.Manifest, "name", p.Name) },
        new VsCodeIntegration(),
    };

    private void BindHotkeys(HotkeyService hk, MainViewModel vm)
    {
        hk.Bind("next", async () => await vm.CycleThemeAsync(+1));
        hk.Bind("previous", async () => await vm.CycleThemeAsync(-1));
        hk.Bind("sounds", () => vm.Mixer.IsPlaying = !vm.Mixer.IsPlaying);
        hk.Bind("volumeUp", () => vm.Mixer.MasterVolume = Math.Min(1, vm.Mixer.MasterVolume + 0.1));
        hk.Bind("volumeDown", () => vm.Mixer.MasterVolume = Math.Max(0, vm.Mixer.MasterVolume - 0.1));
        hk.Bind("pomodoro", () => vm.Focus.StartPause());
        hk.Bind("widget", () => vm.ShowWidget = !vm.ShowWidget);
        hk.Bind("open", ShowMainWindow);
    }

    /// <summary>Pedidos vindos da linha de comando ou de outra execução do app.</summary>
    private void HandleArgs(IReadOnlyList<string> args)
    {
        if (args.Any(a => a.Equals("--quit", StringComparison.OrdinalIgnoreCase))) { Log.Write("Fechando a pedido do instalador."); ExitApp(); return; }
        var files = args.Where(a => !a.StartsWith("--")).ToList();
        if (files.Count > 0 || args.Count == 0) ShowMainWindow();
        foreach (var f in files) _vm?.ImportFile(f);
    }

    /// <summary>
    /// Executado pelo desinstalador: devolve o Windows ao estado original (papel de parede, cores, apps),
    /// religa as notificações se um modo foco ficou ativo e remove o início automático. Sem janelas.
    /// </summary>
    private static int RunUninstallCleanup(AppPaths paths)
    {
        Log.Write("Desinstalação: restaurando o Windows original.");
        var code = 0;
        try
        {
            if (!File.Exists(paths.DatabasePath)) return 0;
            var store = new SqliteStateStore(paths.DatabasePath);
            var settings = new AppSettings(store);

            if (settings.Get("focus.notificationsBackup") is { } json)
            {
                try
                {
                    new FocusModeService().Restore(JsonSerializer.Deserialize<RegistryValueSnapshot>(json)!);
                    settings.Set("focus.notificationsBackup", null);
                }
                catch (Exception ex) { Log.Write("Desinstalação: notificações", ex); code = 1; }
            }

            var applier = new ThemeApplier(new WallpaperService(), new AppearanceService(), store, paths.BackupDirectory,
                CreateIntegrations(paths), settings.IntegrationEnabled);
            if (applier.HasBaseline)
            {
                var result = applier.Restore();
                foreach (var c in result.Components) Log.Write($"Desinstalação: {c.Component} = {c.Status} {c.Message}");
                if (result.Components.Any(c => c.Status == ComponentStatus.Failed)) code = 1;
            }
            try { new StartupService().Disable(); } catch (Exception ex) { Log.Write("Desinstalação: início automático", ex); }
        }
        catch (Exception ex) { Log.Write("Desinstalação", ex); code = 1; }
        return code;
    }

    private void ShowMainWindow()
    {
        if (_window == null) return;
        _window.Show();
        if (_window.WindowState == WindowState.Minimized) _window.WindowState = WindowState.Normal;
        _window.Activate();
        _window.Topmost = true;  // garante que venha para frente
        _window.Topmost = false;
        _window.Focus();
    }

    private void UpdateWidget(AppSettings settings)
    {
        if (_vm == null) return;
        if (_vm.ShowWidget)
        {
            _widget ??= new WidgetWindow(_vm, settings, ShowMainWindow);
            _widget.Topmost = _vm.WidgetTopmost;
            _widget.Show();
        }
        else
        {
            _widget?.Hide();
        }
    }

    private void UpdateAnimatedWallpaper()
    {
        if (_wall == null || _vm == null) return;
        _wall.PauseOnBattery = _vm.AnimationPauseOnBattery;
        if (_vm.AnimatedWallpaper) _wall.Show(_vm.ActiveTheme?.Package); else _wall.Stop();
    }

    private void ExitApp()
    {
        if (_window != null) { _window.AllowClose = true; _window.Close(); }
        Shutdown();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        try { _vm?.Focus.EndFocusMode(); } catch { } // nunca deixar as notificações desligadas
        _widget?.Close();
        _wall?.Dispose();
        _hotkeys?.Dispose();
        _mic?.Dispose();
        _radio?.Dispose();
        _audio?.Dispose();
        _tray?.Dispose();
        _instance?.Dispose();
        if (_vm != null) Log.Write("Atmosphere encerrado.");
        base.OnExit(e);
    }

    private void OnUnhandled(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        Log.Write("Erro não tratado", e.Exception);
        _vm?.ShowMessage(Loc.T("Ocorreu um erro inesperado: ") + e.Exception.Message, true);
        e.Handled = true;
    }
}
