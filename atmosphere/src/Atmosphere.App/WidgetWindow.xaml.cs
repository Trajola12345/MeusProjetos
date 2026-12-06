using System.Windows;
using System.Windows.Input;
using Atmosphere.App.ViewModels;
using Atmosphere.Core.Services;

namespace Atmosphere.App;

/// <summary>Widget flutuante: relógio, Pomodoro, sons e ambiente ativo. Arraste para mover; a posição é lembrada.</summary>
public partial class WidgetWindow : Window
{
    private readonly AppSettings _settings;
    private readonly Action _openMain;
    private readonly MainViewModel _vm;

    public WidgetWindow(MainViewModel vm, AppSettings settings, Action openMain)
    {
        InitializeComponent();
        _vm = vm;
        _settings = settings;
        _openMain = openMain;
        DataContext = vm;

        var area = SystemParameters.WorkArea;
        Left = settings.GetDouble("widget.left", area.Right - 300);
        Top = settings.GetDouble("widget.top", area.Top + 40);
        Loaded += (_, _) => KeepOnScreen();
        LocationChanged += (_, _) =>
        {
            _settings.SetDouble("widget.left", Left);
            _settings.SetDouble("widget.top", Top);
        };
    }

    private void KeepOnScreen()
    {
        var v = new Rect(SystemParameters.VirtualScreenLeft, SystemParameters.VirtualScreenTop, SystemParameters.VirtualScreenWidth, SystemParameters.VirtualScreenHeight);
        if (Left < v.Left || Left > v.Right - 80 || Top < v.Top || Top > v.Bottom - 80)
        {
            Left = SystemParameters.WorkArea.Right - ActualWidth - 20;
            Top = SystemParameters.WorkArea.Top + 40;
        }
    }

    private void Panel_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState == MouseButtonState.Pressed) DragMove();
    }

    private void Open_Click(object sender, RoutedEventArgs e) => _openMain();

    private void Hide_Click(object sender, RoutedEventArgs e) => _vm.ShowWidget = false;
}
