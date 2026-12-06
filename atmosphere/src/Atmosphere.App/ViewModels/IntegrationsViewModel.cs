using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Input;
using Atmosphere.Core.Abstractions;
using Atmosphere.Core.Services;
using Atmosphere.Windows.Integrations;

namespace Atmosphere.App.ViewModels;

public sealed class IntegrationItemViewModel : ObservableObject
{
    private readonly AppSettings _settings;
    private string _detail = "";
    private bool _installed;

    public IntegrationItemViewModel(IAppIntegration integration, AppSettings settings)
    {
        Integration = integration;
        _settings = settings;
        Refresh();
    }

    public IAppIntegration Integration { get; }
    public string Name => Integration.Name;
    public string Description => Integration.Description;
    public string Detail { get => _detail; private set => Set(ref _detail, value); }
    public bool Installed { get => _installed; private set => Set(ref _installed, value); }
    public bool IsBrowser => Integration is BrowserThemeIntegration;

    public bool Enabled
    {
        get => _settings.IntegrationEnabled(Integration.Id);
        set { _settings.SetBool("integration." + Integration.Id, value); OnPropertyChanged(); }
    }

    public void Refresh()
    {
        try
        {
            var d = Integration.Detect();
            Installed = d.Installed;
            Detail = d.Detail;
        }
        catch (Exception ex) { Installed = false; Detail = "Erro ao detectar: " + ex.Message; }
    }
}

/// <summary>Tela "Aplicativos": o que é compatível, liga/desliga por aplicativo e instalação do tema do navegador.</summary>
public sealed class IntegrationsViewModel : ObservableObject
{
    private readonly BrowserThemeIntegration? _browser;
    private readonly Action<string, bool> _notify;

    public IntegrationsViewModel(IEnumerable<IAppIntegration> integrations, AppSettings settings, Action<string, bool> notify)
    {
        _notify = notify;
        foreach (var i in integrations) Items.Add(new IntegrationItemViewModel(i, settings));
        _browser = integrations.OfType<BrowserThemeIntegration>().FirstOrDefault();
        RefreshCommand = new RelayCommand(() => { foreach (var i in Items) i.Refresh(); });
        InstallChromeCommand = new RelayCommand(() => Install(Browser.Chrome), () => BrowserThemeIntegration.ExePath(Browser.Chrome) != null);
        InstallEdgeCommand = new RelayCommand(() => Install(Browser.Edge), () => BrowserThemeIntegration.ExePath(Browser.Edge) != null);
        OpenBrowserFolderCommand = new RelayCommand(() => { _browser?.EnsureFolder(); Services.Shell.OpenFolder(_browser!.Folder); });
    }

    public ObservableCollection<IntegrationItemViewModel> Items { get; } = new();
    public string BrowserFolder => _browser?.Folder ?? "";

    public ICommand RefreshCommand { get; }
    public ICommand InstallChromeCommand { get; }
    public ICommand InstallEdgeCommand { get; }
    public ICommand OpenBrowserFolderCommand { get; }

    private void Install(Browser b)
    {
        if (_browser == null) return;
        try
        {
            _browser.EnsureFolder();
            Clipboard.SetText(_browser.Folder);
            BrowserThemeIntegration.OpenExtensionsPage(b);
            _notify($"Abri a página de extensões do {b}. Ligue o \"Modo do desenvolvedor\", clique em \"Carregar sem compactação\" e cole a pasta (já está na área de transferência): {_browser.Folder}", false);
        }
        catch (Exception ex) { _notify("Não foi possível abrir o navegador: " + ex.Message, true); }
    }
}
