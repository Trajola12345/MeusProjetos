using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Atmosphere.Core.Color;
using Atmosphere.Core.Models;

namespace Atmosphere.App.Services;

/// <summary>
/// A própria interface do Atmosphere acompanha a paleta do tema selecionado, com transição suave.
/// Os pincéis ficam em Application.Resources e são usados via DynamicResource.
/// </summary>
public static class UiPalette
{
    public const string Bg = "BgBrush", Surface = "SurfaceBrush", Surface2 = "Surface2Brush", Text = "TextBrush",
        Muted = "MutedBrush", Accent = "AccentBrush", OnAccent = "OnAccentBrush", Line = "LineBrush";

    private static readonly string[] Keys = { Bg, Surface, Surface2, Text, Muted, Accent, OnAccent, Line };

    public static void Initialize(ResourceDictionary resources)
    {
        foreach (var key in Keys)
            resources[key] = new SolidColorBrush(Colors.Gray);
        Apply(resources, new ThemePalette(), animate: false);
    }

    public static void Apply(ResourceDictionary resources, ThemePalette p, bool animate = true)
    {
        Rgb P(string hex, string fallback) => Rgb.TryParse(hex, out var c) ? c : Rgb.Parse(fallback);
        var bg = P(p.Background, "#16181D");
        var surface = P(p.Surface, "#20232A");
        var text = P(p.Text, "#EDEDED");
        var muted = P(p.TextMuted, "#A0A4AB");
        var accent = P(p.Accent, "#7C9CBF");

        var targets = new Dictionary<string, Color>
        {
            [Bg] = ToColor(bg),
            [Surface] = ToColor(surface),
            [Surface2] = Mix(ToColor(surface), ToColor(text), 0.07),
            [Text] = ToColor(text),
            [Muted] = ToColor(muted),
            [Accent] = ToColor(accent),
            [OnAccent] = accent.RelativeLuminance() > 0.42 ? Color.FromRgb(0x14, 0x14, 0x14) : Colors.White,
            [Line] = Color.FromArgb(0x26, text.R, text.G, text.B),
        };

        foreach (var (key, color) in targets)
        {
            if (resources[key] is not SolidColorBrush brush || brush.IsFrozen)
            {
                resources[key] = new SolidColorBrush(color);
                continue;
            }
            if (animate)
            {
                var anim = new ColorAnimation(color, TimeSpan.FromMilliseconds(450))
                {
                    EasingFunction = new CubicEase { EasingMode = EasingMode.EaseInOut },
                };
                brush.BeginAnimation(SolidColorBrush.ColorProperty, anim);
            }
            else
            {
                brush.BeginAnimation(SolidColorBrush.ColorProperty, null);
                brush.Color = color;
            }
        }
    }

    public static Color ToColor(Rgb c) => Color.FromRgb(c.R, c.G, c.B);

    private static Color Mix(Color a, Color b, double t) => Color.FromRgb(
        (byte)(a.R + (b.R - a.R) * t), (byte)(a.G + (b.G - a.G) * t), (byte)(a.B + (b.B - a.B) * t));
}
