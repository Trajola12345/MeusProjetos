using System.Windows.Input;

namespace Atmosphere.App.Views;

public partial class FocusPage : System.Windows.Controls.UserControl
{
    public FocusPage() => InitializeComponent();

    private void NewTask_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        if (DataContext is ViewModels.MainViewModel vm && vm.Focus.AddTaskCommand.CanExecute(null)) vm.Focus.AddTaskCommand.Execute(null);
        e.Handled = true;
    }
}
