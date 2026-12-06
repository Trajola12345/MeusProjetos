using System.Windows;
using Atmosphere.App.ViewModels;

namespace Atmosphere.App;

public partial class ThemeEditorWindow : Window
{
    private readonly ThemeEditorViewModel _vm;

    public ThemeEditorWindow(ThemeEditorViewModel vm)
    {
        InitializeComponent();
        _vm = vm;
        DataContext = vm;
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        // Confirma a edição do campo com foco (os campos atualizam ao perder o foco).
        if (System.Windows.Input.Keyboard.FocusedElement is System.Windows.Controls.TextBox tb)
            tb.GetBindingExpression(System.Windows.Controls.TextBox.TextProperty)?.UpdateSource();
        if (_vm.Save()) DialogResult = true;
    }
}
