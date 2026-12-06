using System.Windows.Input;
using Atmosphere.App.ViewModels;

namespace Atmosphere.App.Views;

public partial class SoundsPage : System.Windows.Controls.UserControl
{
    public SoundsPage() => InitializeComponent();

    /// <summary>Enter no campo do endereço toca a rádio.</summary>
    private void RadioUrl_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter || DataContext is not MainViewModel vm) return;
        if (!vm.Mixer.Radio.IsActive) vm.Mixer.Radio.PlayStopCommand.Execute(null);
        e.Handled = true;
    }
}
