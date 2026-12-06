using System.Windows;
using System.Windows.Threading;
using Atmosphere.App.Services;
using Atmosphere.App.ViewModels;
using Atmosphere.Core.Services;
using Atmosphere.Core.Themes;
using Atmosphere.Data;
using Atmosphere.Windows;

namespace Atmosphere.App;

public partial class App : Application
{
    private SingleInstance? _instance;
    private TrayIcon? _tray;
    private MainWindow? _window;
    private MainViewModel? _vm;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        _instance = new SingleInstance();
        if (!_instance.IsFirst)
        {
            // Já está rodando: só traz a janela para frente.
            _instance.SignalFirstInstance();
            Shutdown();
            return;
        }

        var paths = new AppPaths();
        Log.Init(paths.LogDirectory);
        Log.Write("Atmosphere iniciado.");
        DispatcherUnhandledException += OnUnhandled;

        try
        {
            var store = new SqliteStateStore(paths.DatabasePath);
            var settings = new AppSettings(store);
            var applier = new ThemeApplier(new WallpaperService(), new AppearanceService(), store, paths.BackupDirectory);

            UiPalette.Initialize(Resources);
            _vm = new MainViewModel(paths, new ThemeRepository(), applier, settings, new StartupService());
            _window = new MainWindow(_vm);
            _window.HiddenToTray += (_, _) =>
            {
                if (settings.TrayHintShown) return;
                settings.TrayHintShown = true;
                _tray?.ShowHint("O Atmosphere continua aqui", "Clique no ícone para abrir ou trocar de ambiente. Para sair, use o menu do ícone.");
            };

            _tray = new TrayIcon(_vm, ShowMainWindow, ExitApp);
            _instance.ListenForActivation(() => Dispatcher.BeginInvoke(ShowMainWindow));

            var minimized = e.Args.Any(a => string.Equals(a, "--minimized", StringComparison.OrdinalIgnoreCase));
            if (!minimized) ShowMainWindow();
        }
        catch (Exception ex)
        {
            Log.Write("Falha na inicialização", ex);
            MessageBox.Show("O Atmosphere não conseguiu iniciar:\n\n" + ex.Message + $"\n\nDetalhes em {paths.LogDirectory}",
                "Atmosphere", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
        }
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

    private void ExitApp()
    {
        if (_window != null) { _window.AllowClose = true; _window.Close(); }
        Shutdown();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _tray?.Dispose();
        _instance?.Dispose();
        Log.Write("Atmosphere encerrado.");
        base.OnExit(e);
    }

    private void OnUnhandled(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        Log.Write("Erro não tratado", e.Exception);
        _vm?.ShowMessage("Ocorreu um erro inesperado: " + e.Exception.Message, true);
        e.Handled = true;
    }
}
