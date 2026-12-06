using Atmosphere.App.ViewModels;
using WinForms = System.Windows.Forms;

namespace Atmosphere.App.Services;

/// <summary>Ícone na bandeja: troca rápida de ambiente, restaurar e sair.</summary>
public sealed class TrayIcon : IDisposable
{
    private readonly WinForms.NotifyIcon _icon;
    private readonly MainViewModel _vm;
    private readonly Action _showWindow;
    private readonly Action _exit;

    public TrayIcon(MainViewModel vm, Action showWindow, Action exit)
    {
        _vm = vm;
        _showWindow = showWindow;
        _exit = exit;

        _icon = new WinForms.NotifyIcon
        {
            Icon = LoadIcon(),
            Text = "Atmosphere",
            Visible = true,
            ContextMenuStrip = new WinForms.ContextMenuStrip(),
        };
        _icon.DoubleClick += (_, _) => _showWindow();
        _icon.MouseClick += (_, e) => { if (e.Button == WinForms.MouseButtons.Left) _showWindow(); };
        _vm.ThemesChanged += (_, _) => Rebuild();
        _vm.Mixer.StateChanged += (_, _) => Rebuild();
        _vm.WidgetToggled += (_, _) => Rebuild();
        _icon.ContextMenuStrip!.Opening += (_, _) => Rebuild(); // estado do Pomodoro sempre atual
        Rebuild();
    }

    public void ShowHint(string title, string text) =>
        _icon.ShowBalloonTip(4000, title, text, WinForms.ToolTipIcon.Info);

    private void Rebuild()
    {
        var menu = _icon.ContextMenuStrip!;
        menu.Items.Clear();

        var open = new WinForms.ToolStripMenuItem(Loc.T("Abrir Atmosphere"), null, (_, _) => _showWindow());
        open.Font = new System.Drawing.Font(open.Font, System.Drawing.FontStyle.Bold);
        menu.Items.Add(open);
        menu.Items.Add(new WinForms.ToolStripSeparator());

        foreach (var theme in _vm.Themes)
        {
            var t = theme;
            var item = new WinForms.ToolStripMenuItem(t.Name, null, async (_, _) =>
            {
                _vm.Selected = t;
                await _vm.ApplyAsync(t);
            }) { Checked = t.IsActive };
            menu.Items.Add(item);
        }

        menu.Items.Add(new WinForms.ToolStripSeparator());
        menu.Items.Add(new WinForms.ToolStripMenuItem(_vm.Mixer.PlayLabel, null, (_, _) => _vm.Mixer.IsPlaying = !_vm.Mixer.IsPlaying));
        menu.Items.Add(new WinForms.ToolStripMenuItem(_vm.Focus.IsActive ? $"Pomodoro: {_vm.Focus.StartPauseLabel}" : Loc.T("Começar foco (Pomodoro)"), null, (_, _) => _vm.Focus.StartPause()));
        menu.Items.Add(new WinForms.ToolStripMenuItem(_vm.ShowWidget ? Loc.T("Esconder widget") : Loc.T("Mostrar widget"), null, (_, _) => _vm.ShowWidget = !_vm.ShowWidget));
        menu.Items.Add(new WinForms.ToolStripSeparator());
        menu.Items.Add(new WinForms.ToolStripMenuItem(Loc.T("Restaurar Windows original"), null, async (_, _) => await _vm.RestoreAsync())
        {
            Enabled = _vm.HasBaseline,
        });
        menu.Items.Add(new WinForms.ToolStripMenuItem(Loc.T("Sair"), null, (_, _) => _exit()));

        var active = _vm.ActiveTheme?.Name;
        var text = active == null ? "Atmosphere" : $"Atmosphere · {active}";
        _icon.Text = text.Length > 63 ? text[..63] : text; // limite do Windows
    }

    private static System.Drawing.Icon LoadIcon()
    {
        try
        {
            var info = System.Windows.Application.GetResourceStream(new Uri("pack://application:,,,/Assets/atmosphere.ico"));
            if (info != null)
            {
                using var stream = info.Stream;
                return new System.Drawing.Icon(stream, WinForms.SystemInformation.SmallIconSize);
            }
        }
        catch { }
        return System.Drawing.SystemIcons.Application;
    }

    public void Dispose()
    {
        _icon.Visible = false;
        _icon.Dispose();
    }
}
