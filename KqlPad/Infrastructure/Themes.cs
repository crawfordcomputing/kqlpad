using System.Text.Json;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Effects;
using KqlPad.Models;

namespace KqlPad.Infrastructure;

/// <summary>Which picture <see cref="Views.RetroBackdrop"/> draws behind the empty state.</summary>
public enum BackdropScene { Uplink, Phosphor, Scope, Synthwave }

/// <summary>Colours for the KQL syntax highlighter.</summary>
public sealed record SyntaxColors(Color Plain, Color Keyword, Color Func, Color String, Color Number, Color Pipe, Color Table, Color Comment);

/// <summary>
/// One complete look. Primary is the loud accent (primary button, prompt marker, title glow),
/// Secondary the cool/info accent (ghost buttons, category headers, focus), Tertiary a third hue for gradients.
/// </summary>
public sealed record Theme(
    string Id, string Name, BackdropScene Scene,
    Color BgDeep, Color BgPanel, Color BgRaised, Color BgInput, Color Line,
    Color Text, Color TextDim, Color Label, Color Heading,
    Color Primary, Color Secondary, Color Tertiary, Color Success, Color Error,
    Color Select, Color Hover, Color ScrollThumb, Color GridLine, Color PrimaryText, Color Caption,
    Color[] WindowBg, Color[] Accent, SyntaxColors Syntax);

public static class Themes
{
    static Color C(string hex) => (Color)ColorConverter.ConvertFromString(hex);
    static Color[] Cs(params string[] hex) => hex.Select(C).ToArray();

    /// <summary>Night-shift command centre: wireframe globe and uplink arcs, ice blue with signal orange.</summary>
    public static readonly Theme Uplink = new(
        "uplink", "Uplink", BackdropScene.Uplink,
        C("#040A16"), C("#081226"), C("#0E1C36"), C("#050C1A"), C("#1D3458"),
        C("#D6E6FF"), C("#6F8BB3"), C("#8FC3FF"), C("#F2F7FF"),
        C("#FF8A3D"), C("#5CC8FF"), C("#3D7BFF"), C("#7CF2A0"), C("#FF5D5D"),
        C("#18315C"), C("#10213F"), C("#2A4A7A"), C("#0F1E38"), C("#FFFFFF"), C("#060E1E"),
        Cs("#0A1630", "#040A16", "#02060E"), Cs("#FF8A3D", "#FFC46B", "#5CC8FF"),
        new(C("#D6E6FF"), C("#FFB45C"), C("#5CC8FF"), C("#9FE88D"), C("#FF8A7A"), C("#FF8A3D"), C("#8FC3FF"), C("#56709A")));

    /// <summary>Amber monochrome terminal: scanlines, tube vignette and a boot readout.</summary>
    public static readonly Theme Phosphor = new(
        "phosphor", "Phosphor", BackdropScene.Phosphor,
        C("#0A0703"), C("#120C05"), C("#1C1308"), C("#080502"), C("#3A2810"),
        C("#FFC966"), C("#9C7434"), C("#FFB000"), C("#FFE6B0"),
        C("#FF7A1A"), C("#FFB000"), C("#C98A1E"), C("#FFE29A"), C("#FF4B2B"),
        C("#3A2508"), C("#24180A"), C("#5A3D12"), C("#20160A"), C("#FFF1D0"), C("#0D0904"),
        Cs("#140C03", "#0A0703", "#070502"), Cs("#FF7A1A", "#FFB000", "#FFD98A"),
        new(C("#FFC966"), C("#FFE6A8"), C("#FFB000"), C("#FF9A3C"), C("#FF7A1A"), C("#FFF4D6"), C("#F2C46D"), C("#7A5A2A")));

    /// <summary>Dual-trace oscilloscope: graticule, yellow CH1, teal CH2, magenta math trace.</summary>
    public static readonly Theme Scope = new(
        "scope", "Scope", BackdropScene.Scope,
        C("#05090A"), C("#091013"), C("#0F1A1E"), C("#040809"), C("#1E3338"),
        C("#D6F5EE"), C("#6E9690"), C("#7FE8D4"), C("#F4FFFC"),
        C("#FFD23F"), C("#3FF0D0"), C("#FF5FD2"), C("#8CFF6B"), C("#FF5A4E"),
        C("#13302E"), C("#0E2022"), C("#24494A"), C("#0F1C1E"), C("#FFFFFF"), C("#070D0E"),
        Cs("#071412", "#05090A", "#030607"), Cs("#FFD23F", "#9BE88A", "#3FF0D0"),
        new(C("#D6F5EE"), C("#FFD23F"), C("#3FF0D0"), C("#FFA44F"), C("#FF7A6B"), C("#FF5FD2"), C("#8CFF6B"), C("#557A75")));

    /// <summary>The original striped-sun look.</summary>
    public static readonly Theme Synthwave = new(
        "synthwave", "Synthwave", BackdropScene.Synthwave,
        C("#07070F"), C("#0C0C1C"), C("#14142B"), C("#080814"), C("#2A2A58"),
        C("#DCE0FF"), C("#7F87BD"), C("#A98BFF"), C("#FFFFFF"),
        C("#FF2E97"), C("#00F0FF"), C("#9D4DFF"), C("#39FF88"), C("#FF5C7A"),
        C("#2D1050"), C("#1A1A40"), C("#3C2F80"), C("#16163A"), C("#FFFFFF"), C("#0A0A18"),
        Cs("#0E0622", "#07070F", "#041019"), Cs("#FF2E97", "#9D4DFF", "#00F0FF"),
        new(C("#E4E6FF"), C("#FEDE5D"), C("#36F9F6"), C("#FF8B39"), C("#F97E72"), C("#FF7EDB"), C("#72F1B8"), C("#6E76A8")));

    public static IReadOnlyList<Theme> All { get; } = [Uplink, Phosphor, Scope, Synthwave];

    public static Theme Current { get; private set; } = Uplink;

    public static event Action? Changed;

    static string SettingsFile => Path.Combine(AppPaths.Root, "settings.json");

    sealed record Settings(string? Theme);

    /// <summary>Applies the saved theme (or the default). Call before the first window is created.</summary>
    public static void Load()
    {
        string? id = null;
        try
        {
            if (File.Exists(SettingsFile))
                id = JsonSerializer.Deserialize<Settings>(File.ReadAllText(SettingsFile), AppJson.Options)?.Theme;
        }
        catch { /* unreadable settings fall back to the default theme */ }
        Apply(All.FirstOrDefault(t => t.Id == id) ?? Uplink, save: false);
    }

    public static void Apply(Theme t, bool save = true)
    {
        Current = t;
        var r = Application.Current.Resources;

        void Brush(string key, Color c) { var b = new SolidColorBrush(c); b.Freeze(); r[key] = b; }
        void Glow(string key, Color c, double blur, double opacity)
        {
            var e = new DropShadowEffect { Color = c, BlurRadius = blur, ShadowDepth = 0, Opacity = opacity };
            e.Freeze();
            r[key] = e;
        }
        static Color A(Color c, byte a) => Color.FromArgb(a, c.R, c.G, c.B);
        static LinearGradientBrush Gradient(Color[] stops, Point end)
        {
            var g = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = end };
            for (var i = 0; i < stops.Length; i++) g.GradientStops.Add(new GradientStop(stops[i], (double)i / (stops.Length - 1)));
            g.Freeze();
            return g;
        }

        Brush("BgDeepBrush", t.BgDeep);
        Brush("BgPanelBrush", t.BgPanel);
        Brush("BgRaisedBrush", t.BgRaised);
        Brush("BgInputBrush", t.BgInput);
        Brush("LineBrush", t.Line);
        Brush("TextBrush", t.Text);
        Brush("TextDimBrush", t.TextDim);
        Brush("LabelBrush", t.Label);
        Brush("HeadingBrush", t.Heading);
        Brush("PrimaryBrush", t.Primary);
        Brush("SecondaryBrush", t.Secondary);
        Brush("TertiaryBrush", t.Tertiary);
        Brush("SuccessBrush", t.Success);
        Brush("ErrorBrush", t.Error);
        Brush("SelectBrush", t.Select);
        Brush("HoverBrush", t.Hover);
        Brush("ScrollThumbBrush", t.ScrollThumb);
        Brush("GridLineBrush", t.GridLine);
        Brush("PrimaryTextBrush", t.PrimaryText);
        Brush("PanelBgBrush", A(t.BgPanel, 0xB0));
        Brush("HeaderBgBrush", A(t.Caption, 0xD8));
        Brush("EmptyBgBrush", A(t.BgDeep, 0xB0));
        foreach (byte a in new byte[] { 0x14, 0x22, 0x55, 0x99, 0xCC }) Brush($"PrimaryA{a:X2}", A(t.Primary, a));
        foreach (byte a in new byte[] { 0x0F, 0x25, 0x44, 0x55, 0x80 }) Brush($"SecondaryA{a:X2}", A(t.Secondary, a));

        r["WindowBgBrush"] = Gradient(t.WindowBg, new Point(1, 1));
        r["AccentGradientBrush"] = Gradient(t.Accent, new Point(1, 0));

        Glow("GlowPrimary", t.Primary, 16, 0.7);
        Glow("GlowPrimaryStrong", t.Primary, 12, 1);
        Glow("GlowSecondary", t.Secondary, 14, 0.55);
        Glow("GlowSuccess", t.Success, 10, 0.9);
        Glow("GlowTitle", t.Primary, 18, 0.75);
        Glow("GlowTitleLarge", t.Primary, 26, 0.85);
        Glow("GlowHeading", t.Secondary, 14, 0.45);

        foreach (Window w in Application.Current.Windows) ConsoleChrome.Apply(w);

        if (save)
        {
            try
            {
                Directory.CreateDirectory(AppPaths.Root);
                File.WriteAllText(SettingsFile, JsonSerializer.Serialize(new Settings(t.Id), AppJson.Options));
            }
            catch { /* the theme still applies for this session */ }
        }

        Changed?.Invoke();
    }
}
