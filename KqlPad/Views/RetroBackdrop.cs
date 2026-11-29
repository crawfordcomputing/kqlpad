using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using KqlPad.Infrastructure;

namespace KqlPad.Views;

/// <summary>Empty-state art. Draws the current theme's <see cref="BackdropScene"/>.</summary>
public sealed class RetroBackdrop : FrameworkElement
{
    readonly DispatcherTimer _blink = new() { Interval = TimeSpan.FromMilliseconds(530) };
    bool _cursorOn = true;

    public RetroBackdrop()
    {
        _blink.Tick += (_, _) => { _cursorOn = !_cursorOn; InvalidateVisual(); };
        Loaded += (_, _) => { Themes.Changed += OnThemeChanged; UpdateTimer(); };
        Unloaded += (_, _) => { Themes.Changed -= OnThemeChanged; _blink.Stop(); };
        IsVisibleChanged += (_, _) => { UpdateTimer(); InvalidateVisual(); };
    }

    void OnThemeChanged() { UpdateTimer(); InvalidateVisual(); }

    // Only the phosphor terminal animates (its cursor), and only while it is on screen.
    void UpdateTimer()
    {
        var run = IsVisible && Themes.Current.Scene == BackdropScene.Phosphor
                  && SystemParameters.ClientAreaAnimation; // off when Windows animations are turned off
        if (run) _blink.Start(); else { _blink.Stop(); _cursorOn = true; }
    }

    protected override void OnRenderSizeChanged(SizeChangedInfo sizeInfo)
    {
        base.OnRenderSizeChanged(sizeInfo);
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        double w = ActualWidth, h = ActualHeight;
        if (w < 80 || h < 80) return;
        var t = Themes.Current;
        switch (t.Scene)
        {
            case BackdropScene.Uplink: DrawUplink(dc, t, w, h); break;
            case BackdropScene.Phosphor: DrawPhosphor(dc, t, w, h); break;
            case BackdropScene.Scope: DrawScope(dc, t, w, h); break;
            default: DrawSynthwave(dc, w, h); break;
        }
    }

    // ---- helpers -----------------------------------------------------------------------------

    static Color A(Color c, byte a) => Color.FromArgb(a, c.R, c.G, c.B);
    static Brush Frozen(Brush b) { b.Freeze(); return b; }
    static Brush Solid(Color c) => Frozen(new SolidColorBrush(c));
    static Pen P(Color c, double thickness)
    {
        var p = new Pen(new SolidColorBrush(c), thickness) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
        p.Freeze();
        return p;
    }
    static Brush Radial(Color inner, Color outer) => Frozen(new RadialGradientBrush(inner, outer));

    static StreamGeometry Polyline(IReadOnlyList<Point> pts)
    {
        var g = new StreamGeometry();
        using (var ctx = g.Open())
        {
            ctx.BeginFigure(pts[0], false, false);
            ctx.PolyLineTo(pts.Skip(1).ToList(), true, true);
        }
        g.Freeze();
        return g;
    }

    /// <summary>Phosphor-style trace: a wide faint bloom under a bright core.</summary>
    static void Trace(DrawingContext dc, Geometry g, Color c, double core = 1.6)
    {
        dc.DrawGeometry(null, P(A(c, 28), core * 5), g);
        dc.DrawGeometry(null, P(A(c, 70), core * 2.2), g);
        dc.DrawGeometry(null, P(c, core), g);
    }

    FormattedText Text(string s, Color c, double size, bool bold = false) =>
        new(s, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
            new Typeface(new FontFamily("Cascadia Mono, Consolas"), FontStyles.Normal, bold ? FontWeights.Bold : FontWeights.Normal, FontStretches.Normal),
            size, Solid(c), VisualTreeHelper.GetDpi(this).PixelsPerDip);

    // ---- Uplink: wireframe globe with uplink arcs ---------------------------------------------

    const double Deg = Math.PI / 180;

    readonly record struct V3(double X, double Y, double Z)
    {
        public static V3 FromLatLon(double lat, double lon) =>
            new(Math.Cos(lat * Deg) * Math.Cos(lon * Deg), Math.Cos(lat * Deg) * Math.Sin(lon * Deg), Math.Sin(lat * Deg));
        public V3 Scale(double k) => new(X * k, Y * k, Z * k);
    }

    sealed class Globe(double cx, double cy, double r, double lon0, double tilt)
    {
        readonly double _cl = Math.Cos(lon0 * Deg), _sl = Math.Sin(lon0 * Deg), _ct = Math.Cos(tilt * Deg), _st = Math.Sin(tilt * Deg);

        /// <summary>Screen point plus depth (positive = facing the viewer).</summary>
        public (Point P, double Depth) Project(V3 v)
        {
            var a = v.X * _cl + v.Y * _sl;
            var b = -v.X * _sl + v.Y * _cl;
            var sy = _ct * v.Z - _st * a;
            var depth = _st * v.Z + _ct * a;
            return (new Point(cx + r * b, cy - r * sy), depth);
        }

        /// <summary>True when the point is hidden behind the sphere.</summary>
        public bool Occluded(V3 v)
        {
            var (p, depth) = Project(v);
            if (depth >= 0) return false;
            var dx = (p.X - cx) / r; var dy = (p.Y - cy) / r;
            return dx * dx + dy * dy < 1;
        }
    }

    /// <summary>Splits a 3D path into runs of visible / hidden points and strokes each with its pen.</summary>
    static void Path3D(DrawingContext dc, Globe g, IEnumerable<V3> path, Pen front, Pen? back)
    {
        var run = new List<Point>();
        bool? hidden = null;
        void Flush()
        {
            if (run.Count > 1)
            {
                var pen = hidden == true ? back : front;
                if (pen != null) dc.DrawGeometry(null, pen, Polyline(run));
            }
        }
        foreach (var v in path)
        {
            var h = g.Occluded(v);
            var p = g.Project(v).P;
            if (hidden != null && h != hidden)
            {
                run.Add(p);
                Flush();
                run = [p];
            }
            else run.Add(p);
            hidden = h;
        }
        Flush();
    }

    static readonly (double Lat, double Lon)[] Nodes =
    [
        (40.7, -74.0), (51.5, -0.1), (59.3, 18.1), (6.5, 3.4), (-23.5, -46.6), (-33.9, 18.4), (33.7, -84.4), (64.1, -21.9),
    ];
    static readonly (int From, int To)[] Links = [(0, 1), (1, 2), (1, 3), (0, 4), (4, 5), (3, 5), (6, 0), (7, 1), (0, 7)];

    void DrawUplink(DrawingContext dc, Theme t, double w, double h)
    {
        // dot matrix
        var dot = Solid(A(t.Secondary, 22));
        const double step = 22;
        for (var y = step / 2; y < h; y += step)
            for (var x = step / 2; x < w; x += step)
                dc.DrawRectangle(dot, null, new Rect(x - 0.75, y - 0.75, 1.5, 1.5));

        double r = Math.Min(w * 0.24, h * 0.29);
        double cx = w / 2, cy = Math.Max(h * 0.6, 150 + r);
        if (cy + r > h - 18) cy = h - 18 - r;
        var g = new Globe(cx, cy, r, -28, 24);

        dc.DrawEllipse(Radial(A(t.Secondary, 46), A(t.Secondary, 0)), null, new Point(cx, cy), r * 1.7, r * 1.7);
        dc.DrawEllipse(Solid(A(t.BgDeep, 235)), null, new Point(cx, cy), r, r);

        var front = P(A(t.Secondary, 105), 1);
        var back = P(A(t.Secondary, 22), 1);
        for (var lon = -180; lon < 180; lon += 20)
            Path3D(dc, g, Enumerable.Range(0, 73).Select(i => V3.FromLatLon(-90 + i * 2.5, lon)), front, back);
        for (var lat = -60; lat <= 60; lat += 20)
            Path3D(dc, g, Enumerable.Range(0, 145).Select(i => V3.FromLatLon(lat, -180 + i * 2.5)),
                lat == 0 ? P(A(t.Secondary, 160), 1.2) : front, back);

        // limb
        dc.DrawEllipse(null, P(A(t.Secondary, 50), 6), new Point(cx, cy), r, r);
        dc.DrawEllipse(null, P(A(t.Secondary, 210), 1.4), new Point(cx, cy), r, r);

        // orbits, hidden where they pass behind the globe
        foreach (var (inc, k, sat) in new[] { (58.0, 1.32, 0.62), (-18.0, 1.5, 3.9) })
        {
            V3 Orbit(double a) => new V3(Math.Cos(a), Math.Sin(a) * Math.Cos(inc * Deg), Math.Sin(a) * Math.Sin(inc * Deg)).Scale(k);
            Path3D(dc, g, Enumerable.Range(0, 181).Select(i => Orbit(i * 2 * Math.PI / 180)), P(A(t.Tertiary, 150), 1), null);
            var sp = g.Project(Orbit(sat)).P;
            dc.DrawEllipse(Solid(A(t.Heading, 60)), null, sp, 6, 6);
            dc.DrawEllipse(Solid(t.Heading), null, sp, 2.4, 2.4);
        }

        // uplink arcs between ground stations, lifted off the surface
        foreach (var (from, to) in Links)
        {
            var p0 = V3.FromLatLon(Nodes[from].Lat, Nodes[from].Lon);
            var p1 = V3.FromLatLon(Nodes[to].Lat, Nodes[to].Lon);
            var omega = Math.Acos(Math.Clamp(p0.X * p1.X + p0.Y * p1.Y + p0.Z * p1.Z, -1, 1));
            var arc = Enumerable.Range(0, 41).Select(i =>
            {
                var s = i / 40.0;
                double a = Math.Sin((1 - s) * omega) / Math.Sin(omega), b = Math.Sin(s * omega) / Math.Sin(omega);
                var v = new V3(a * p0.X + b * p1.X, a * p0.Y + b * p1.Y, a * p0.Z + b * p1.Z);
                return v.Scale(1 + 0.22 * omega * Math.Sin(Math.PI * s));
            }).ToList();
            var visible = new List<Point>();
            foreach (var v in arc)
            {
                if (g.Occluded(v)) { if (visible.Count > 1) Trace(dc, Polyline(visible), t.Primary, 1.3); visible.Clear(); }
                else visible.Add(g.Project(v).P);
            }
            if (visible.Count > 1) Trace(dc, Polyline(visible), t.Primary, 1.3);
        }

        foreach (var (lat, lon) in Nodes)
        {
            var v = V3.FromLatLon(lat, lon);
            if (g.Occluded(v)) continue;
            var p = g.Project(v).P;
            dc.DrawEllipse(Solid(A(t.Primary, 55)), null, p, 7, 7);
            dc.DrawEllipse(null, P(t.Primary, 1.2), p, 4, 4);
            dc.DrawEllipse(Solid(t.Heading), null, p, 1.6, 1.6);
        }
    }

    // ---- Phosphor: amber CRT with a boot readout ----------------------------------------------

    static readonly Brush Scanlines = MakeScanlines();

    static Brush MakeScanlines()
    {
        var tile = new GeometryDrawing(new SolidColorBrush(Color.FromArgb(70, 0, 0, 0)), null, new RectangleGeometry(new Rect(0, 2, 1, 1)));
        var b = new DrawingBrush(tile)
        {
            TileMode = TileMode.Tile, Viewport = new Rect(0, 0, 1, 3), ViewportUnits = BrushMappingMode.Absolute,
            Viewbox = new Rect(0, 0, 1, 3), ViewboxUnits = BrushMappingMode.Absolute,
        };
        b.Freeze();
        return b;
    }

    void DrawPhosphor(DrawingContext dc, Theme t, double w, double h)
    {
        var screen = new Rect(14, 14, w - 28, h - 28);
        var tube = new RectangleGeometry(screen, 34, 34);
        dc.PushClip(tube);

        dc.DrawRectangle(Radial(A(t.Secondary, 34), A(t.Secondary, 0)), null, screen);

        var queries = App.Library.Categories.Sum(c => c.Queries.Count);
        var categories = App.Library.Categories.Count;
        var clients = App.Profiles.Profiles.Count;
        string[] lines =
        [
            $"QUERY LIBRARY ......... {queries} QUERIES IN {categories} CATEGORIES",
            $"CLIENT PROFILES ....... {clients}",
            $"LOG ANALYTICS ......... {(clients > 0 ? "STANDING BY" : "NO CLIENT SET")}",
            "",
            "PICK A QUERY ON THE LEFT TO LOAD IT",
        ];

        var size = Math.Clamp(w / 52, 12, 16);
        var lineH = size * 1.7;
        var blockW = lines.Max(l => Text(l, t.Text, size).Width);
        var x = Math.Round(Math.Max(40, (w - blockW) / 2));
        var y = Math.Round(Math.Max(170, h * 0.42));

        for (var i = 0; i < lines.Length; i++)
            Glowing(dc, lines[i], i == lines.Length - 1 ? t.Heading : t.Text, t.Secondary, size, new Point(x, y + i * lineH));

        var prompt = new Point(x, y + (lines.Length + 1) * lineH);
        Glowing(dc, ">", t.Primary, t.Primary, size, prompt);
        if (_cursorOn)
        {
            var cw = Text("M", t.Text, size).Width;
            var cursor = new Rect(prompt.X + cw * 2, prompt.Y + 2, cw, size * 1.15);
            dc.DrawRectangle(Solid(A(t.Primary, 60)), null, Rect.Inflate(cursor, 3, 3));
            dc.DrawRectangle(Solid(t.Primary), null, cursor);
        }

        dc.DrawRectangle(Scanlines, null, screen);
        // tube curvature: corners fall off into the dark
        var vignette = new RadialGradientBrush
        {
            GradientStops = { new GradientStop(Color.FromArgb(0, 0, 0, 0), 0.55), new GradientStop(Color.FromArgb(200, 0, 0, 0), 1.05) },
        };
        dc.DrawRectangle(Frozen(vignette), null, screen);
        dc.Pop();

        dc.DrawGeometry(null, P(A(t.Secondary, 40), 6), tube);
        dc.DrawGeometry(null, P(A(t.Secondary, 110), 1), tube);
    }

    void Glowing(DrawingContext dc, string s, Color c, Color glow, double size, Point at)
    {
        if (s.Length == 0) return;
        var halo = Text(s, A(glow, 45), size);
        foreach (var (dx, dy) in new[] { (-1.2, 0.0), (1.2, 0.0), (0.0, -1.2), (0.0, 1.2) })
            dc.DrawText(halo, new Point(at.X + dx, at.Y + dy));
        dc.DrawText(Text(s, c, size), at);
    }

    // ---- Scope: dual-trace oscilloscope -------------------------------------------------------

    void DrawScope(DrawingContext dc, Theme t, double w, double h)
    {
        const int cols = 10, rows = 8;
        double top = 150, bottom = 44;
        var d = Math.Floor(Math.Min((w - 64) / cols, (h - top - bottom) / rows));
        if (d < 12) d = Math.Floor(Math.Min((w - 32) / cols, (h - 40) / rows));
        double gw = d * cols, gh = d * rows;
        double gx = Math.Round((w - gw) / 2), gy = Math.Round(Math.Max(top, (h - bottom - gh)));
        if (gy + gh > h - 8) gy = Math.Round((h - gh) / 2);
        double midX = gx + gw / 2, midY = gy + gh / 2;
        var grid = new Rect(gx, gy, gw, gh);

        dc.DrawRectangle(Radial(A(t.Secondary, 26), A(t.Secondary, 0)), null, Rect.Inflate(grid, gw * 0.15, gh * 0.15));

        var minor = P(A(t.Secondary, 26), 1);
        var axis = P(A(t.Secondary, 70), 1);
        for (var i = 1; i < cols; i++) dc.DrawLine(minor, new Point(gx + i * d + 0.5, gy), new Point(gx + i * d + 0.5, gy + gh));
        for (var j = 1; j < rows; j++) dc.DrawLine(minor, new Point(gx, gy + j * d + 0.5), new Point(gx + gw, gy + j * d + 0.5));
        dc.DrawLine(axis, new Point(midX + 0.5, gy), new Point(midX + 0.5, gy + gh));
        dc.DrawLine(axis, new Point(gx, midY + 0.5), new Point(gx + gw, midY + 0.5));
        for (var k = 1; k < cols * 5; k++)
        {
            var len = k % 5 == 0 ? 0 : 4;
            dc.DrawLine(axis, new Point(gx + k * d / 5 + 0.5, midY - len), new Point(gx + k * d / 5 + 0.5, midY + len + 1));
        }
        for (var k = 1; k < rows * 5; k++)
        {
            var len = k % 5 == 0 ? 0 : 4;
            dc.DrawLine(axis, new Point(midX - len, gy + k * d / 5 + 0.5), new Point(midX + len + 1, gy + k * d / 5 + 0.5));
        }
        dc.DrawRectangle(null, P(A(t.Secondary, 90), 1), new Rect(gx + 0.5, gy + 0.5, gw, gh));

        dc.PushClip(new RectangleGeometry(grid));

        // CH1: a damped sine burst that re-triggers every three cycles, always at a zero crossing
        double ch1Y = gy + d * 2.2;
        var period = d * 1.25;
        var ch1 = new List<Point>();
        for (var x = 0.0; x <= gw; x += 1.5)
        {
            var phase = x / (period * 3) % 1;
            var y = Math.Sin(x / period * 2 * Math.PI) * Math.Exp(-phase * 2.4) * d * 1.25;
            ch1.Add(new Point(gx + x, ch1Y - y));
        }
        Trace(dc, Polyline(ch1), t.Primary);

        // CH2: a serial data line with a little overshoot on every edge
        double ch2Hi = gy + d * 5.1, ch2Lo = gy + d * 6.3;
        const string bits = "0110100111010010110011101001";
        var bitW = gw / bits.Length;
        var ch2 = new List<Point>();
        var level = bits[0] == '1';
        ch2.Add(new Point(gx, level ? ch2Hi : ch2Lo));
        for (var i = 1; i <= bits.Length; i++)
        {
            var x = gx + i * bitW;
            var next = i < bits.Length ? bits[i] == '1' : level;
            if (next != level)
            {
                var from = level ? ch2Hi : ch2Lo; var to = next ? ch2Hi : ch2Lo;
                var over = (to - from) * 0.12;
                ch2.Add(new Point(x, from));
                ch2.Add(new Point(x + 1.5, to + over));
                ch2.Add(new Point(x + 4, to - over * 0.4));
                ch2.Add(new Point(x + 7, to));
                level = next;
            }
            else ch2.Add(new Point(x, level ? ch2Hi : ch2Lo));
        }
        Trace(dc, Polyline(ch2), t.Secondary);
        dc.Pop();

        // channel ground markers and trigger level
        void Marker(string label, Color c, double y)
        {
            var g = new StreamGeometry();
            using (var ctx = g.Open())
            {
                ctx.BeginFigure(new Point(gx - 14, y - 6), true, true);
                ctx.PolyLineTo([new Point(gx - 4, y - 6), new Point(gx, y), new Point(gx - 4, y + 6), new Point(gx - 14, y + 6)], true, true);
            }
            g.Freeze();
            dc.DrawGeometry(Solid(c), null, g);
            var ft = Text(label, t.BgDeep, 10, bold: true);
            dc.DrawText(ft, new Point(gx - 12, y - ft.Height / 2));
        }
        if (gx >= 16)
        {
            Marker("1", t.Primary, ch1Y);
            Marker("2", t.Secondary, (ch2Hi + ch2Lo) / 2);
        }
        var trig = new StreamGeometry();
        using (var ctx = trig.Open())
        {
            ctx.BeginFigure(new Point(midX - 6, gy - 10), true, true);
            ctx.PolyLineTo([new Point(midX + 6, gy - 10), new Point(midX, gy - 2)], true, true);
        }
        trig.Freeze();
        dc.DrawGeometry(Solid(t.Tertiary), null, trig);

        // readouts under the graticule
        var ry = gy + gh + 10;
        if (ry + 16 < h)
        {
            var x = gx;
            foreach (var (s, c) in new[] { ("CH1  500mV", t.Primary), ("CH2  2.00V", t.Secondary), ("M 10.0ms", t.TextDim), ("T  1.20V", t.Tertiary) })
            {
                var ft = Text(s, c, 12);
                dc.DrawText(ft, new Point(x, ry));
                x += ft.Width + 28;
            }
        }
    }

    // ---- Synthwave: striped sun, horizon and perspective grid ---------------------------------

    static void DrawSynthwave(DrawingContext dc, double w, double h)
    {
        double horizon = h * 0.64;
        double cx = w / 2;

        dc.DrawRectangle(Frozen(new LinearGradientBrush(Color.FromArgb(0, 255, 46, 151), Color.FromArgb(70, 255, 46, 151), 90)),
            null, new Rect(0, horizon * 0.35, w, horizon * 0.65));

        double r = Math.Min(w * 0.14, horizon * 0.29);
        double cy = horizon - r * 0.7;
        dc.DrawEllipse(Frozen(new RadialGradientBrush(Color.FromArgb(90, 255, 46, 151), Color.FromArgb(0, 255, 46, 151))),
            null, new Point(cx, cy), r * 1.9, r * 1.9);

        Geometry sun = new EllipseGeometry(new Point(cx, cy), r, r);
        var stripes = new GeometryGroup();
        for (var k = 0; k < 7; k++)
        {
            double top = cy + r * (0.12 + k * 0.115);
            stripes.Children.Add(new RectangleGeometry(new Rect(cx - r - 2, top, 2 * r + 4, 1.5 + k * 1.6)));
        }
        sun = Geometry.Combine(sun, stripes, GeometryCombineMode.Exclude, null);
        var sunBrush = new LinearGradientBrush(Color.FromRgb(0xFE, 0xDE, 0x5D), Color.FromRgb(0xFF, 0x2E, 0x97), 90);
        dc.PushClip(new RectangleGeometry(new Rect(0, 0, w, horizon)));
        dc.DrawGeometry(Frozen(sunBrush), null, sun);
        dc.Pop();

        dc.DrawRectangle(Frozen(new LinearGradientBrush(Color.FromRgb(0x1C, 0x08, 0x3C), Color.FromRgb(0x08, 0x08, 0x14), 90)),
            null, new Rect(0, horizon, w, h - horizon));

        dc.PushClip(new RectangleGeometry(new Rect(0, horizon, w, h - horizon)));
        var vert = P(Color.FromArgb(120, 255, 46, 151), 1);
        var spacing = w / 9.0;
        for (var i = -16; i <= 16; i++)
            dc.DrawLine(vert, new Point(cx + i * spacing * 0.06, horizon), new Point(cx + i * spacing, h));
        const int rows = 12;
        for (var j = 1; j <= rows; j++)
        {
            double t = (double)j / rows;
            double y = horizon + (h - horizon) * Math.Pow(t, 2.2);
            dc.DrawLine(P(Color.FromArgb((byte)(40 + 130 * t), 157, 77, 255), 1), new Point(0, y), new Point(w, y));
        }
        dc.Pop();

        dc.DrawLine(P(Color.FromRgb(0x00, 0xF0, 0xFF), 2), new Point(0, horizon), new Point(w, horizon));
        dc.DrawRectangle(Frozen(new LinearGradientBrush(Color.FromArgb(90, 0, 240, 255), Color.FromArgb(0, 0, 240, 255), 90)),
            null, new Rect(0, horizon, w, 14));
    }
}
