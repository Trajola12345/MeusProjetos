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

    // Guia passo a passo da instalação no navegador.
    private Browser? _guide;
    public bool ShowGuide => _guide != null;
    public string GuideTitle => _guide == Browser.Edge ? "Instalar o tema no Edge" : "Instalar o tema no Chrome";
    public string GuideAddress => _guide is { } b ? BrowserThemeIntegration.ExtensionsAddress(b) : "";
    public string GuideDevMode => _guide == Browser.Edge
        ? "Ligue a chave \"Modo de desenvolvedor\" (no menu da esquerda, lá embaixo)."
        : "Ligue a chave \"Modo do desenvolvedor\" (no canto superior direito).";
    public string GuideLoad => _guide == Browser.Edge
        ? "Clique em \"Carregar descompactada\". Na janela de pasta, clique na barra de endereço lá em cima, aperte Ctrl+V e Enter, e clique em \"Selecionar pasta\"."
        : "Clique em \"Carregar sem compactação\". Na janela de pasta, clique na barra de endereço lá em cima, aperte Ctrl+V e Enter, e clique em \"Selecionar pasta\".";
    public ICommand CopyAddressCommand => new RelayCommand(() => Copy(GuideAddress, "Endereço copiado. Cole na barra de endereço do navegador e aperte Enter."));
    public ICommand CopyFolderCommand => new RelayCommand(() => { _browser?.EnsureFolder(); Copy(BrowserFolder, "Pasta copiada. Cole na janela de escolher pasta (Ctrl+V)."); });
    public ICommand CloseGuideCommand => new RelayCommand(() => SetGuide(null));

    private void SetGuide(Browser? b)
    {
        _guide = b;
        foreach (var n in new[] { nameof(ShowGuide), nameof(GuideTitle), nameof(GuideAddress), nameof(GuideDevMode), nameof(GuideLoad) }) OnPropertyChanged(n);
    }

    private void Copy(string text, string message)
    {
        try { Clipboard.SetText(text); _notify(message, false); }
        catch (Exception ex) { _notify("Não consegui copiar: " + ex.Message, true); }
    }

    private void Install(Browser b)
    {
        if (_browser == null) return;
        try
        {
            _browser.EnsureFolder();
            SetGuide(b);
            Clipboard.SetText(BrowserThemeIntegration.ExtensionsAddress(b)); // passo 1 já copiado
            BrowserThemeIntegration.OpenBrowser(b);
            _notify($"Abri o {b} e copiei o endereço {BrowserThemeIntegration.ExtensionsAddress(b)}: cole na barra de endereço e siga os passos na tela Aplicativos.", false);
        }
        catch (Exception ex) { _notify("Não foi possível abrir o navegador: " + ex.Message, true); }
    }
}
