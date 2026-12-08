using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Atmosphere.Core.Animation;
using Atmosphere.Core.Models;
using Atmosphere.Windows;
using WinForms = System.Windows.Forms;

namespace Atmosphere.App.Services;

/// <summary>
/// Papel de parede animado (v0.6): uma janela atrás dos ícones da área de trabalho mostra a imagem do tema
/// com partículas por cima (chuva, neve, estrelas...). O papel de parede "de verdade" continua sendo a imagem
/// estática aplicada pelo Windows; fechar a janela simplesmente volta a mostrá-la.
/// Pausa sozinho com jogo/vídeo em tela cheia, janela maximizada, tela bloqueada e (opcional) na bateria.
/// </summary>
public sealed class AnimatedWallpaper : IDisposable
{
    private HwndSource? _source;
    private ParticleLayer? _layer;
    private DesktopLayer.Host? _host;
    private readonly DispatcherTimer _frame = new(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(33) };
    private readonly DispatcherTimer _watch = new() { Interval = TimeSpan.FromSeconds(1) };
    private DateTime _last = DateTime.UtcNow;
    private string? _themeId;
    private int _checks;

    public AnimatedWallpaper()
    {
        _frame.Tick += (_, _) => Tick();
        _watch.Tick += (_, _) => CheckPause();
        Microsoft.Win32.SystemEvents.DisplaySettingsChanged += OnDisplayChanged;
    }

    public bool PauseOnBattery { get; set; } = true;
    public bool IsRunning => _source != null;
    public bool IsPaused { get; private set; }

    /// <summary>Mostra a animação do tema (ou fecha, se o tema não tiver animação).</summary>
    public void Show(ThemePackage? theme)
    {
        var anim = theme == null ? ThemeAnimation.Off : ThemeAnimation.From(theme.Manifest);
        if (theme?.WallpaperPath == null || anim.Effect == WallpaperEffect.None) { Stop(); return; }
        if (_themeId == theme.Id && _source != null) return;
        Stop();
        try
        {
            _host = DesktopLayer.Find(m => Log.Write("Papel de parede animado: " + m));
            if (_host == null) { Log.Write("Papel de parede animado: camada da área de trabalho não encontrada."); return; }
            _themeId = theme.Id;
            Build(theme, anim);
        }
        catch (Exception ex)
        {
            Log.Write("Papel de parede animado: falhou", ex);
            Stop();
        }
    }

    public void Stop()
    {
        _frame.Stop(); _watch.Stop();
        var hadWindow = _source != null;
        try { _source?.Dispose(); } catch (Exception ex) { Log.Write("Papel de parede animado: ao fechar", ex); }
        _source = null; _layer = null; _themeId = null;
        if (hadWindow) DesktopLayer.Refresh(_host);
        _host = null;
    }

    private void Build(ThemePackage theme, ThemeAnimation anim)
    {
        var (vx, vy, vw, vh) = DesktopLayer.VirtualScreen();
        var image = LoadImage(theme.WallpaperPath!);
        double sx, sy; // pixels físicos -> unidades WPF (escala do monitor principal)
        using (var g = System.Drawing.Graphics.FromHwnd(IntPtr.Zero)) { sx = g.DpiX / 96.0; sy = g.DpiY / 96.0; }
        var canvas = new Canvas { Background = Brushes.Black, ClipToBounds = true, Width = vw / sx, Height = vh / sy };

        var areas = new List<Rect>();
        foreach (var s in WinForms.Screen.AllScreens)
        {
            var r = new Rect((s.Bounds.X - vx) / sx, (s.Bounds.Y - vy) / sy, s.Bounds.Width / sx, s.Bounds.Height / sy);
            areas.Add(r);
            var img = new Image { Source = image, Stretch = Stretch.UniformToFill, Width = r.Width, Height = r.Height, ClipToBounds = true };
            Canvas.SetLeft(img, r.X); Canvas.SetTop(img, r.Y);
            canvas.Children.Add(img);
        }
        _layer = new ParticleLayer(anim, areas) { Width = canvas.Width, Height = canvas.Height, IsHitTestVisible = false };
        canvas.Children.Add(_layer);

        // Janela "crua" (HwndSource), não um Window do WPF: o Window reaplica os próprios estilos e desfaria o
        // WS_CHILD/WS_EX_LAYERED de que o Windows 11 24H2 precisa. Criada invisível; o DesktopLayer mostra.
        var p = new HwndSourceParameters("AtmosphereAnimatedWallpaper", vw, vh)
        {
            WindowStyle = unchecked((int)0x80000000), // WS_POPUP, sem WS_VISIBLE
            ExtendedWindowStyle = 0x80 | 0x08000000,  // WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE
            PositionX = 0, PositionY = 0,
        };
        var source = new HwndSource(p) { SizeToContent = SizeToContent.Manual };
        source.CompositionTarget.BackgroundColor = Colors.Black;
        source.RootVisual = canvas;
        _source = source;

        if (!DesktopLayer.Attach(source.Handle, _host!, m => Log.Write("Papel de parede animado: " + m)))
            Log.Write("Papel de parede animado: a janela não ficou visível depois de anexada.");

        _last = DateTime.UtcNow;
        IsPaused = false;
        _frame.Start(); _watch.Start();
        Log.Write($"Papel de parede animado: {ThemeAnimation.Id(anim.Effect)} em {areas.Count} monitor(es){(_host!.Raised ? " (24H2+)" : "")}.");
    }

    private static BitmapSource LoadImage(string path)
    {
        var img = new BitmapImage();
        img.BeginInit();
        img.UriSource = new Uri(path);
        img.CacheOption = BitmapCacheOption.OnLoad;
        img.DecodePixelWidth = Math.Min(3840, Math.Max(1920, WinForms.Screen.AllScreens.Max(s => s.Bounds.Width)));
        img.EndInit();
        img.Freeze();
        return img;
    }

    private void Tick()
    {
        var now = DateTime.UtcNow;
        var dt = (float)(now - _last).TotalSeconds;
        _last = now;
        _layer?.Step(dt);
    }

    private void CheckPause()
    {
        // O Explorer pode ter reiniciado ou recriado o fundo: reanexa.
        if (_source != null && _host != null && ++_checks % 5 == 0 && !DesktopLayer.Reassert(_source.Handle, _host))
        {
            Log.Write("Papel de parede animado: a área de trabalho mudou; reanexando.");
            var id = _themeId;
            Stop();
            if (id != null) Show(ThemeLookup?.Invoke(id));
            return;
        }
        bool pause;
        try
        {
            pause = DesktopLayer.DesktopHidden()
                    || (PauseOnBattery && WinForms.SystemInformation.PowerStatus.PowerLineStatus == WinForms.PowerLineStatus.Offline);
        }
        catch { pause = false; }
        if (pause == IsPaused) return;
        IsPaused = pause;
        if (pause) _frame.Stop(); else { _last = DateTime.UtcNow; _frame.Start(); }
    }

    private void OnDisplayChanged(object? sender, EventArgs e)
    {
        // Resolução ou monitores mudaram: recria no novo tamanho.
        Application.Current?.Dispatcher.BeginInvoke(() =>
        {
            if (_source == null || _themeId == null) return;
            var id = _themeId;
            var theme = ThemeLookup?.Invoke(id);
            Stop();
            Show(theme);
        });
    }

    /// <summary>Para recriar a janela depois de mudança de monitores.</summary>
    public Func<string, ThemePackage?>? ThemeLookup { get; set; }

    public void Dispose()
    {
        Microsoft.Win32.SystemEvents.DisplaySettingsChanged -= OnDisplayChanged;
        Stop();
    }
}

/// <summary>Desenha as partículas de um <see cref="ParticleSystem"/> por monitor.</summary>
public sealed class ParticleLayer : FrameworkElement
{
    private readonly List<(ParticleSystem System, Rect Area)> _systems = new();
    private readonly Color _color;
    private readonly WallpaperEffect _effect;
    private readonly Brush[] _fill = new Brush[16];
    private readonly Brush[] _glow = new Brush[16];
    private readonly Pen[,] _pen = new Pen[16, 4];
    private readonly Brush[] _leafFill;

    public ParticleLayer(ThemeAnimation anim, IReadOnlyList<Rect> areas)
    {
        _effect = anim.Effect;
        var c = anim.Color ?? ParticleSystem.DefaultColor(anim.Effect);
        _color = Color.FromRgb(c.R, c.G, c.B);
        var seed = 11;
        foreach (var a in areas) _systems.Add((new ParticleSystem(anim, (float)a.Width, (float)a.Height, seed++), a));

        for (var i = 0; i < 16; i++)
        {
            var alpha = (byte)(i * 17);
            var col = Color.FromArgb(alpha, _color.R, _color.G, _color.B);
            _fill[i] = Freeze(new SolidColorBrush(col));
            var g = new RadialGradientBrush(col, Color.FromArgb(0, _color.R, _color.G, _color.B));
            g.GradientStops.Insert(1, new GradientStop(Color.FromArgb((byte)(alpha * 0.45), _color.R, _color.G, _color.B), 0.35));
            _glow[i] = Freeze(g);
            for (var w = 0; w < 4; w++)
            {
                var pen = new Pen(_fill[i], 0.6 + w * 0.5) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
                pen.Freeze();
                _pen[i, w] = pen;
            }
        }
        // folhas de outono: alguns tons
        _leafFill = new[] { "#D9822B", "#C4542C", "#E3B23C", "#9C5A2E" }
            .Select(h => Freeze(new SolidColorBrush((Color)ColorConverter.ConvertFromString(h)))).ToArray();
    }

    private static T Freeze<T>(T f) where T : Freezable { f.Freeze(); return f; }

    public void Step(float dt)
    {
        foreach (var (s, _) in _systems) s.Update(dt);
        InvalidateVisual();
    }

    private static int Level(float alpha) => Math.Clamp((int)(alpha * 15f + 0.5f), 0, 15);

    protected override void OnRender(DrawingContext dc)
    {
        foreach (var (s, area) in _systems)
        {
            dc.PushClip(new RectangleGeometry(area));
            dc.PushTransform(new TranslateTransform(area.X, area.Y));
            var i = 0;
            foreach (ref readonly var p in s.Particles)
            {
                i++;
                if (!p.Alive || p.Alpha <= 0.02f) continue;
                var lv = Level(p.Alpha);
                switch (p.Shape)
                {
                    case ParticleShape.Streak:
                        var len = _effect is WallpaperEffect.Stars ? 0.12f : 0.028f;
                        dc.DrawLine(_pen[lv, Math.Clamp((int)p.Size, 0, 3)], new Point(p.X, p.Y), new Point(p.X - p.VX * len, p.Y - p.VY * len));
                        break;
                    case ParticleShape.Dot:
                        dc.DrawEllipse(_fill[lv], null, new Point(p.X, p.Y), p.Size, p.Size);
                        break;
                    case ParticleShape.Glow:
                        dc.DrawEllipse(_glow[lv], null, new Point(p.X, p.Y), p.Size * 4, p.Size * 4);
                        dc.DrawEllipse(_fill[lv], null, new Point(p.X, p.Y), p.Size * 0.6, p.Size * 0.6);
                        break;
                    case ParticleShape.Ring:
                        dc.DrawEllipse(null, _pen[lv, 1], new Point(p.X, p.Y), p.Size, p.Size);
                        dc.DrawEllipse(_fill[Math.Min(15, lv + 2)], null, new Point(p.X - p.Size * 0.35, p.Y - p.Size * 0.35), p.Size * 0.18, p.Size * 0.18);
                        break;
                    case ParticleShape.Petal:
                    case ParticleShape.Leaf:
                        dc.PushTransform(new RotateTransform(p.Rotation * 57.2958, p.X, p.Y));
                        var fill = p.Shape == ParticleShape.Leaf ? _leafFill[i % _leafFill.Length] : _fill[lv];
                        dc.DrawEllipse(fill, null, new Point(p.X, p.Y), p.Size, p.Size * (0.45 + 0.2 * Math.Abs(Math.Sin(p.Phase * 2))));
                        dc.Pop();
                        break;
                    case ParticleShape.Star:
                        dc.DrawEllipse(_glow[lv], null, new Point(p.X, p.Y), p.Size * 3, p.Size * 3);
                        dc.DrawEllipse(_fill[lv], null, new Point(p.X, p.Y), p.Size * 0.7, p.Size * 0.7);
                        if (p.Size > 1.8f && lv > 9)
                        {
                            dc.DrawLine(_pen[lv / 2, 0], new Point(p.X - p.Size * 3, p.Y), new Point(p.X + p.Size * 3, p.Y));
                            dc.DrawLine(_pen[lv / 2, 0], new Point(p.X, p.Y - p.Size * 3), new Point(p.X, p.Y + p.Size * 3));
                        }
                        break;
                }
            }
            if (s.Flash > 0.01f)
                dc.DrawRectangle(new SolidColorBrush(Color.FromArgb((byte)(s.Flash * 90), 235, 240, 255)), null, new Rect(0, 0, area.Width, area.Height));
            dc.Pop();
            dc.Pop();
        }
    }
}
