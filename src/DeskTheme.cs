using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Web.Script.Serialization;
using System.Windows.Forms;

internal enum ThemePreset
{
    Graphite,
    Obsidian,
    Emerald,
    Light
}

internal sealed class ThemeConfig
{
    public string Preset { get; set; }
    public bool UseCustomAccent { get; set; }
    public string AccentHex { get; set; }
    public int Grain { get; set; }
    public int Blur { get; set; }
    public int Milky { get; set; }
    public int Glow { get; set; }

    public static ThemeConfig CreateDefault()
    {
        return new ThemeConfig {
            Preset = "graphite",
            UseCustomAccent = false,
            AccentHex = "#94A3B8",
            Grain = 16,
            Blur = 32,
            Milky = 9,
            Glow = 65
        };
    }

    public ThemeConfig Clone()
    {
        return new ThemeConfig {
            Preset = Preset,
            UseCustomAccent = UseCustomAccent,
            AccentHex = AccentHex,
            Grain = Grain,
            Blur = Blur,
            Milky = Milky,
            Glow = Glow
        };
    }

    public ThemePreset GetPresetEnum()
    {
        string p = (Preset ?? "graphite").Trim().ToLowerInvariant();
        if (p == "obsidian") return ThemePreset.Obsidian;
        if (p == "emerald") return ThemePreset.Emerald;
        if (p == "light") return ThemePreset.Light;
        return ThemePreset.Graphite;
    }

    public void Clamp()
    {
        if (Grain < 0) Grain = 0; if (Grain > 30) Grain = 30;
        if (Blur < 10) Blur = 10; if (Blur > 48) Blur = 48;
        if (Milky < 2) Milky = 2; if (Milky > 18) Milky = 18;
        if (Glow < 0) Glow = 0; if (Glow > 100) Glow = 100;
        if (String.IsNullOrWhiteSpace(Preset)) Preset = "graphite";
    }

    private static string ConfigPath()
    {
        string dir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "TiebaReplyDesk");
        return Path.Combine(dir, "theme.json");
    }

    public static ThemeConfig Load()
    {
        try {
            string path = ConfigPath();
            if (File.Exists(path)) {
                string json = File.ReadAllText(path, System.Text.Encoding.UTF8);
                var ser = new JavaScriptSerializer();
                var cfg = ser.Deserialize<ThemeConfig>(json);
                if (cfg != null) {
                    cfg.Clamp();
                    return cfg;
                }
            }
        } catch {}
        return CreateDefault();
    }

    public void Save()
    {
        try {
            Clamp();
            string path = ConfigPath();
            string dir = Path.GetDirectoryName(path);
            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
            var ser = new JavaScriptSerializer();
            File.WriteAllText(path, ser.Serialize(this), System.Text.Encoding.UTF8);
        } catch {}
    }
}

internal interface IFrostedBackdropHost
{
    bool PaintFrostedBackground(Graphics g, Control child, bool frosted);
}

internal static class UiTheme
{
    public static readonly float DpiScale = DetectDpiScale();
    public static ThemeConfig Current { get; private set; }
    public static bool IsDark { get; private set; }

    public static Color Canvas { get; private set; }
    public static Color Surface { get; private set; }
    public static Color SurfaceAlt { get; private set; }
    public static Color SurfaceHover { get; private set; }
    public static Color SurfaceSelect { get; private set; }
    public static Color TableRowAlt { get; private set; }
    public static Color SegmentTrack { get; private set; }
    public static Color BarFill { get; private set; }

    public static Color Border { get; private set; }
    public static Color BorderStrong { get; private set; }
    public static Color Divider { get; private set; }

    public static Color Ink { get; private set; }
    public static Color InkSoft { get; private set; }
    public static Color Muted { get; private set; }
    public static Color Faint { get; private set; }

    public static Color Brand { get; private set; }
    public static Color BrandHover { get; private set; }
    public static Color BrandDown { get; private set; }
    public static Color BrandCyan { get; private set; }
    public static Color BrandTint { get; private set; }
    public static Color BrandBorder { get; private set; }
    public static Color BrandText { get; private set; }

    public static Color Emerald { get; private set; }
    public static Color EmeraldHover { get; private set; }
    public static Color EmeraldTint { get; private set; }
    public static Color EmeraldBorder { get; private set; }

    public static Color Amber { get; private set; }
    public static Color AmberTint { get; private set; }
    public static Color AmberBorder { get; private set; }

    public static Color Rose { get; private set; }
    public static Color RoseTint { get; private set; }
    public static Color RoseBorder { get; private set; }

    public static Color OrbPrimary { get; private set; }
    public static Color OrbSecondary { get; private set; }
    public static Color OrbTertiary { get; private set; }

    private static Bitmap grainBitmap;
    private static int grainCachedValue = -1;
    private static bool grainCachedDark = true;

    private static readonly Dictionary<string, Font> FontCache = new Dictionary<string, Font>();

    static UiTheme()
    {
        Apply(ThemeConfig.Load());
    }

    private static float DetectDpiScale()
    {
        try {
            using (var g = Graphics.FromHwnd(IntPtr.Zero)) {
                float scale = g.DpiX / 96f;
                return Math.Max(1f, Math.Min(2.5f, scale));
            }
        } catch {
            return 1f;
        }
    }

    public static int S(int px) { return (int)Math.Round(px * DpiScale); }
    public static float Sf(float px) { return px * DpiScale; }
    public static Padding Pad(int l, int t, int r, int b) { return new Padding(S(l), S(t), S(r), S(b)); }
    public static Padding Pad(int all) { int v = S(all); return new Padding(v, v, v, v); }

    public static Color ParseHex(string hex, Color fallback)
    {
        if (String.IsNullOrWhiteSpace(hex)) return fallback;
        string s = hex.Trim().TrimStart('#');
        int v;
        if (s.Length == 6 && int.TryParse(s, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out v)) {
            return Color.FromArgb(255, (v >> 16) & 0xFF, (v >> 8) & 0xFF, v & 0xFF);
        }
        return fallback;
    }

    public static string ToHex(Color c)
    {
        return String.Format(CultureInfo.InvariantCulture, "#{0:X2}{1:X2}{2:X2}", c.R, c.G, c.B);
    }

    public static Color Mix(Color a, Color b, float t)
    {
        if (t < 0f) t = 0f; if (t > 1f) t = 1f;
        return Color.FromArgb(
            (int)Math.Round(a.A + (b.A - a.A) * t),
            (int)Math.Round(a.R + (b.R - a.R) * t),
            (int)Math.Round(a.G + (b.G - a.G) * t),
            (int)Math.Round(a.B + (b.B - a.B) * t));
    }

    public static Color ShiftHue(Color c, float degrees)
    {
        float h, s, l;
        RgbToHsl(c, out h, out s, out l);
        h = (h + degrees) % 360f;
        if (h < 0f) h += 360f;
        return HslToRgb(h, Math.Min(1f, Math.Max(0.25f, s)), Math.Min(0.72f, Math.Max(0.38f, l)));
    }

    private static void RgbToHsl(Color c, out float h, out float s, out float l)
    {
        float r = c.R / 255f, g = c.G / 255f, b = c.B / 255f;
        float max = Math.Max(r, Math.Max(g, b));
        float min = Math.Min(r, Math.Min(g, b));
        l = (max + min) / 2f;
        if (Math.Abs(max - min) < 0.0001f) {
            h = 0f; s = 0f;
            return;
        }
        float d = max - min;
        s = l > 0.5f ? d / (2f - max - min) : d / (max + min);
        if (max == r) h = ((g - b) / d + (g < b ? 6f : 0f)) * 60f;
        else if (max == g) h = ((b - r) / d + 2f) * 60f;
        else h = ((r - g) / d + 4f) * 60f;
    }

    private static Color HslToRgb(float h, float s, float l)
    {
        if (s <= 0.0001f) {
            int v = (int)Math.Round(l * 255f);
            return Color.FromArgb(255, v, v, v);
        }
        float q = l < 0.5f ? l * (1f + s) : l + s - l * s;
        float p = 2f * l - q;
        float hk = h / 360f;
        float r = HueChannel(p, q, hk + 1f / 3f);
        float g = HueChannel(p, q, hk);
        float b = HueChannel(p, q, hk - 1f / 3f);
        return Color.FromArgb(255,
            Math.Max(0, Math.Min(255, (int)Math.Round(r * 255f))),
            Math.Max(0, Math.Min(255, (int)Math.Round(g * 255f))),
            Math.Max(0, Math.Min(255, (int)Math.Round(b * 255f))));
    }

    private static float HueChannel(float p, float q, float t)
    {
        if (t < 0f) t += 1f;
        if (t > 1f) t -= 1f;
        if (t < 1f / 6f) return p + (q - p) * 6f * t;
        if (t < 0.5f) return q;
        if (t < 2f / 3f) return p + (q - p) * (2f / 3f - t) * 6f;
        return p;
    }

    public static Color DefaultAccentFor(ThemePreset preset)
    {
        switch (preset) {
            case ThemePreset.Obsidian: return Color.FromArgb(99, 102, 241);
            case ThemePreset.Emerald: return Color.FromArgb(16, 185, 129);
            case ThemePreset.Light: return Color.FromArgb(79, 70, 229);
            default: return Color.FromArgb(148, 163, 184);
        }
    }

    public static void Apply(ThemeConfig cfg)
    {
        if (cfg == null) cfg = ThemeConfig.CreateDefault();
        cfg.Clamp();
        Current = cfg.Clone();
        ThemePreset preset = Current.GetPresetEnum();
        IsDark = preset != ThemePreset.Light;

        Color accent = Current.UseCustomAccent
            ? ParseHex(Current.AccentHex, DefaultAccentFor(preset))
            : DefaultAccentFor(preset);

        if (!IsDark) {
            Canvas = Color.FromArgb(244, 246, 250);
            Surface = Color.FromArgb(255, 255, 255);
            SurfaceAlt = Color.FromArgb(248, 250, 252);
            SurfaceHover = Mix(Surface, accent, 0.06f);
            SurfaceSelect = Mix(Surface, accent, 0.12f);
            TableRowAlt = Color.FromArgb(250, 251, 254);
            SegmentTrack = Color.FromArgb(238, 241, 247);
            BarFill = Surface;

            Border = Color.FromArgb(226, 232, 240);
            BorderStrong = Color.FromArgb(203, 213, 225);
            Divider = Color.FromArgb(241, 245, 249);

            Ink = Color.FromArgb(15, 23, 42);
            InkSoft = Color.FromArgb(51, 65, 85);
            Muted = Color.FromArgb(100, 116, 139);
            Faint = Color.FromArgb(148, 163, 184);

            Brand = accent;
            BrandHover = Mix(accent, Color.Black, 0.12f);
            BrandDown = Mix(accent, Color.Black, 0.24f);
            BrandCyan = Current.UseCustomAccent ? ShiftHue(accent, 34f) : Color.FromArgb(6, 182, 212);
            BrandTint = Mix(Color.White, accent, 0.10f);
            BrandBorder = Mix(Color.White, accent, 0.32f);
            BrandText = Brand;

            Emerald = Color.FromArgb(5, 150, 105);
            EmeraldHover = Color.FromArgb(4, 120, 87);
            EmeraldTint = Color.FromArgb(236, 253, 245);
            EmeraldBorder = Color.FromArgb(167, 243, 208);

            Amber = Color.FromArgb(217, 119, 6);
            AmberTint = Color.FromArgb(255, 251, 235);
            AmberBorder = Color.FromArgb(253, 230, 138);

            Rose = Color.FromArgb(225, 29, 72);
            RoseTint = Color.FromArgb(255, 241, 242);
            RoseBorder = Color.FromArgb(254, 205, 211);

            OrbPrimary = accent;
            OrbSecondary = BrandCyan;
            OrbTertiary = Emerald;
            return;
        }

        // Dark frosted presets
        float milkyBoost = (Current.Milky - 2) / 16f; // 0..1
        Color baseCanvas;
        Color baseSurface;
        if (preset == ThemePreset.Obsidian) {
            baseCanvas = Color.FromArgb(7, 9, 16);
            baseSurface = Mix(Color.FromArgb(17, 21, 34), Color.FromArgb(34, 40, 58), milkyBoost * 0.55f);
        } else if (preset == ThemePreset.Emerald) {
            baseCanvas = Color.FromArgb(5, 11, 10);
            baseSurface = Mix(Color.FromArgb(14, 25, 24), Color.FromArgb(26, 44, 42), milkyBoost * 0.55f);
        } else {
            baseCanvas = Color.FromArgb(10, 11, 14);
            baseSurface = Mix(Color.FromArgb(23, 25, 30), Color.FromArgb(40, 43, 50), milkyBoost * 0.55f);
        }

        Canvas = baseCanvas;
        Surface = baseSurface;
        SurfaceAlt = Mix(baseCanvas, baseSurface, 0.55f);
        TableRowAlt = Mix(baseSurface, Color.White, 0.03f);
        SurfaceHover = Mix(baseSurface, Color.White, 0.08f);
        SurfaceSelect = Mix(baseSurface, accent, 0.24f);
        SegmentTrack = Mix(baseCanvas, Color.Black, 0.35f);
        BarFill = Mix(baseCanvas, baseSurface, 0.65f);

        Border = Mix(baseSurface, Color.White, 0.14f + milkyBoost * 0.08f);
        BorderStrong = Mix(baseSurface, Color.White, 0.22f + milkyBoost * 0.10f);
        Divider = Mix(baseSurface, Color.White, 0.08f);

        Ink = Color.FromArgb(241, 245, 249);
        InkSoft = Color.FromArgb(203, 213, 225);
        Muted = Color.FromArgb(148, 163, 184);
        Faint = Color.FromArgb(100, 116, 139);

        if (preset == ThemePreset.Graphite && !Current.UseCustomAccent) {
            Brand = Color.FromArgb(71, 85, 105);
            BrandHover = Color.FromArgb(88, 103, 125);
            BrandDown = Color.FromArgb(51, 65, 85);
            BrandCyan = Color.FromArgb(100, 116, 139);
            BrandText = Color.FromArgb(226, 232, 240);
            BrandTint = Color.FromArgb(42, 46, 56);
            BrandBorder = Color.FromArgb(82, 90, 106);
            OrbPrimary = Color.FromArgb(160, 174, 192);
            OrbSecondary = Color.FromArgb(100, 116, 139);
            OrbTertiary = Color.FromArgb(203, 213, 225);
        } else {
            Brand = accent;
            BrandHover = Mix(accent, Color.White, 0.12f);
            BrandDown = Mix(accent, Color.Black, 0.18f);
            BrandCyan = Current.UseCustomAccent
                ? ShiftHue(accent, 36f)
                : (preset == ThemePreset.Emerald ? Color.FromArgb(6, 182, 212) : Color.FromArgb(6, 182, 212));
            BrandText = Mix(accent, Color.White, 0.36f);
            BrandTint = Mix(baseSurface, accent, 0.22f);
            BrandBorder = Mix(baseSurface, accent, 0.48f);
            OrbPrimary = accent;
            OrbSecondary = BrandCyan;
            OrbTertiary = preset == ThemePreset.Emerald ? Color.FromArgb(52, 211, 153) : ShiftHue(accent, -34f);
        }

        Emerald = Color.FromArgb(52, 211, 153);
        EmeraldHover = Color.FromArgb(16, 185, 129);
        EmeraldTint = Color.FromArgb(16, 46, 39);
        EmeraldBorder = Color.FromArgb(35, 104, 82);

        Amber = Color.FromArgb(251, 191, 36);
        AmberTint = Color.FromArgb(52, 39, 14);
        AmberBorder = Color.FromArgb(118, 86, 26);

        Rose = Color.FromArgb(251, 113, 133);
        RoseTint = Color.FromArgb(58, 22, 32);
        RoseBorder = Color.FromArgb(128, 46, 65);
    }

    public static Bitmap GetGrainTile()
    {
        int gVal = Current != null ? Current.Grain : 16;
        if (grainBitmap != null && grainCachedValue == gVal && grainCachedDark == IsDark) {
            return grainBitmap;
        }
        if (grainBitmap != null) {
            grainBitmap.Dispose();
            grainBitmap = null;
        }
        grainCachedValue = gVal;
        grainCachedDark = IsDark;

        int size = 128;
        var bmp = new Bitmap(size, size, PixelFormat.Format32bppPArgb);
        if (gVal <= 0) {
            grainBitmap = bmp;
            return bmp;
        }

        // Deterministic fine-grain sandblasted frost texture
        int maxAlpha = IsDark
            ? Math.Min(78, (int)Math.Round(gVal * 2.35))
            : Math.Min(36, (int)Math.Round(gVal * 1.1));
        uint seed = 0x5A17B321u;
        var rect = new Rectangle(0, 0, size, size);
        var data = bmp.LockBits(rect, ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
        try {
            int stride = data.Stride;
            byte[] buf = new byte[stride * size];
            for (int y = 0; y < size; y++) {
                int row = y * stride;
                for (int x = 0; x < size; x++) {
                    seed ^= seed << 13;
                    seed ^= seed >> 17;
                    seed ^= seed << 5;
                    int r1 = (int)(seed & 0xFF);
                    seed ^= seed << 13;
                    seed ^= seed >> 17;
                    seed ^= seed << 5;
                    int r2 = (int)(seed & 0xFF);
                    // Triangular distribution for natural sandblasted frost grain
                    int n = (r1 + r2) >> 1;
                    bool bright = n >= 128;
                    int dist = Math.Abs(n - 128) * 2; // 0..255
                    int a = (dist * maxAlpha) / 255;
                    byte c = bright ? (byte)255 : (byte)0;
                    // Premultiplied ARGB (BGRA byte order)
                    byte pm = (byte)((c * a) / 255);
                    int idx = row + x * 4;
                    buf[idx] = pm;
                    buf[idx + 1] = pm;
                    buf[idx + 2] = pm;
                    buf[idx + 3] = (byte)a;
                }
            }
            Marshal.Copy(buf, 0, data.Scan0, buf.Length);
        } finally {
            bmp.UnlockBits(data);
        }
        grainBitmap = bmp;
        return bmp;
    }

    public static void BuildBackdropPair(Size size, out Bitmap rawBmp, out Bitmap frostedBmp)
    {
        int w = Math.Max(64, size.Width);
        int h = Math.Max(64, size.Height);
        rawBmp = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
        using (var g = Graphics.FromImage(rawBmp)) {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Canvas);

            if (IsDark) {
                float glow = (Current.Glow / 100f);
                if (glow > 0.01f) {
                    // Subtle top ambient sheen
                    using (var topGrad = new LinearGradientBrush(
                        new Rectangle(0, 0, w, Math.Max(1, h / 2)),
                        Color.FromArgb((int)(16 * glow), 255, 255, 255),
                        Color.FromArgb(0, 255, 255, 255), 90f)) {
                        g.FillRectangle(topGrad, 0, 0, w, h / 2);
                    }

                    // Ambient aurora orbs
                    DrawSoftOrb(g, w * 0.14f, h * 0.14f, Math.Max(w, h) * 0.42f, OrbPrimary, (int)(92 * glow));
                    DrawSoftOrb(g, w * 0.86f, h * 0.42f, Math.Max(w, h) * 0.46f, OrbSecondary, (int)(78 * glow));
                    DrawSoftOrb(g, w * 0.42f, h * 0.92f, Math.Max(w, h) * 0.38f, OrbTertiary, (int)(56 * glow));

                    // Diagonal soft light ribbons so frosted refraction clearly shows through cards
                    DrawLightRibbon(g, w, h, h * 0.30f, -13f, OrbPrimary, OrbSecondary, (int)(44 * glow));
                    DrawLightRibbon(g, w, h, h * 0.72f, -11f, OrbSecondary, OrbTertiary, (int)(32 * glow));
                }

                // Subtle micro-grid hint behind glass
                int gridAlpha = (int)Math.Round(9 + 8 * (Current.Glow / 100f));
                using (var gp = new Pen(Color.FromArgb(gridAlpha, 255, 255, 255), 1f)) {
                    int step = Math.Max(22, S(28));
                    for (int x = 0; x < w; x += step) g.DrawLine(gp, x, 0, x, h);
                    for (int y = 0; y < h; y += step) g.DrawLine(gp, 0, y, w, y);
                }
            }
        }

        // Create frosted blurred + milky + sandblasted grain counterpart
        frostedBmp = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
        if (!IsDark) {
            using (var g = Graphics.FromImage(frostedBmp)) {
                g.Clear(Surface);
                if (Current.Grain > 0) {
                    using (var tb = new TextureBrush(GetGrainTile(), WrapMode.Tile)) {
                        g.FillRectangle(tb, 0, 0, w, h);
                    }
                }
            }
            return;
        }

        // Multi-scale fast blur controlled by Current.Blur (10..48)
        float div = 3f + (Current.Blur - 10) * 0.34f; // ~3x to ~16x downscale
        int sw = Math.Max(12, (int)Math.Round(w / div));
        int sh = Math.Max(12, (int)Math.Round(h / div));
        using (var small1 = new Bitmap(sw, sh, PixelFormat.Format32bppPArgb))
        using (var small2 = new Bitmap(Math.Max(8, sw / 2), Math.Max(8, sh / 2), PixelFormat.Format32bppPArgb)) {
            using (var gs = Graphics.FromImage(small1)) {
                gs.InterpolationMode = InterpolationMode.HighQualityBilinear;
                gs.DrawImage(rawBmp, new Rectangle(0, 0, small1.Width, small1.Height));
            }
            using (var gs2 = Graphics.FromImage(small2)) {
                gs2.InterpolationMode = InterpolationMode.HighQualityBilinear;
                gs2.DrawImage(small1, new Rectangle(0, 0, small2.Width, small2.Height));
            }
            using (var g = Graphics.FromImage(frostedBmp)) {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.SmoothingMode = SmoothingMode.HighQuality;
                g.DrawImage(small2, new Rectangle(0, 0, w, h));

                // Dark matte frost tint + milky luminosity
                int darkAlpha = Math.Max(105, Math.Min(195, 178 - Current.Milky * 4));
                using (var darkTint = new SolidBrush(Color.FromArgb(darkAlpha, Surface))) {
                    g.FillRectangle(darkTint, 0, 0, w, h);
                }
                int milkAlpha = Math.Min(42, (int)Math.Round(Current.Milky * 2.1));
                using (var milk = new SolidBrush(Color.FromArgb(milkAlpha, 255, 255, 255))) {
                    g.FillRectangle(milk, 0, 0, w, h);
                }
                // Sandblasted frost grain texture
                if (Current.Grain > 0) {
                    using (var tb = new TextureBrush(GetGrainTile(), WrapMode.Tile)) {
                        g.FillRectangle(tb, 0, 0, w, h);
                    }
                }
            }
        }
    }

    private static void DrawSoftOrb(Graphics g, float cx, float cy, float radius, Color color, int alpha)
    {
        if (alpha <= 0 || radius <= 2f) return;
        using (var path = new GraphicsPath()) {
            path.AddEllipse(cx - radius, cy - radius, radius * 2f, radius * 2f);
            using (var pgb = new PathGradientBrush(path)) {
                pgb.CenterPoint = new PointF(cx, cy);
                pgb.CenterColor = Color.FromArgb(Math.Min(255, alpha), color);
                pgb.SurroundColors = new[] { Color.FromArgb(0, color) };
                g.FillPath(pgb, path);
            }
        }
    }

    private static void DrawLightRibbon(Graphics g, int w, int h, float centerY, float angleDeg, Color c1, Color c2, int alpha)
    {
        if (alpha <= 0) return;
        var st = g.Save();
        try {
            g.TranslateTransform(w * 0.5f, centerY);
            g.RotateTransform(angleDeg);
            float rw = w * 1.45f;
            float rh = Math.Max(48f, h * 0.14f);
            var rc = new RectangleF(-rw / 2f, -rh / 2f, rw, rh);
            using (var grad = new LinearGradientBrush(rc, Color.FromArgb(0, c1), Color.FromArgb(0, c2), 0f)) {
                var cb = new ColorBlend();
                cb.Positions = new[] { 0f, 0.35f, 0.65f, 1f };
                cb.Colors = new[] {
                    Color.FromArgb(0, c1),
                    Color.FromArgb(Math.Min(255, alpha), c1),
                    Color.FromArgb(Math.Min(255, (int)(alpha * 0.85f)), c2),
                    Color.FromArgb(0, c2)
                };
                grad.InterpolationColors = cb;
                g.FillRectangle(grad, rc);
            }
        } finally {
            g.Restore(st);
        }
    }

    public static bool PaintParentSlice(Graphics g, Control c, bool frosted)
    {
        if (c == null) return false;
        Form form = c.FindForm();
        var host = form as IFrostedBackdropHost;
        if (host != null && host.PaintFrostedBackground(g, c, frosted)) {
            return true;
        }
        return false;
    }

    public static Font Face(float size, bool bold)
    {
        string key = size.ToString("0.##", CultureInfo.InvariantCulture) + (bold ? "B" : "R");
        Font f;
        if (!FontCache.TryGetValue(key, out f)) {
            FontCache[key] = f = new Font("Microsoft YaHei UI", size, bold ? FontStyle.Bold : FontStyle.Regular);
        }
        return f;
    }

    public static Color ResolveBg(Control c, Color fallback)
    {
        for (Control p = c != null ? c.Parent : null; p != null; p = p.Parent) {
            var card = p as CardPanel;
            if (card != null) return card.FillColor != Color.Transparent ? card.FillColor : Surface;
            if (p.BackColor != Color.Transparent && p.BackColor.A == 255) return p.BackColor;
        }
        return fallback;
    }

    public static GraphicsPath RoundRect(RectangleF r, float radius)
    {
        var path = new GraphicsPath();
        float d = Math.Max(1f, Math.Min(radius * 2f, Math.Min(r.Width, r.Height)));
        path.AddArc(r.X, r.Y, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    public static void PaintNeonCatMark(Graphics g, Rectangle bounds, float radius)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        var rect = new RectangleF(bounds.X, bounds.Y, bounds.Width - 0.5f, bounds.Height - 0.5f);
        using (var bgPath = RoundRect(rect, radius))
        using (var grad = new LinearGradientBrush(rect, Brand, BrandCyan, 38f)) {
            g.FillPath(grad, bgPath);
        }
        float w = bounds.Width;
        float h = bounds.Height;
        float ox = bounds.X;
        float oy = bounds.Y;
        using (var head = new GraphicsPath()) {
            PointF[] pts = {
                new PointF(ox + w * 0.25f, oy + h * 0.44f),
                new PointF(ox + w * 0.27f, oy + h * 0.23f),
                new PointF(ox + w * 0.42f, oy + h * 0.34f),
                new PointF(ox + w * 0.58f, oy + h * 0.34f),
                new PointF(ox + w * 0.73f, oy + h * 0.23f),
                new PointF(ox + w * 0.75f, oy + h * 0.44f),
                new PointF(ox + w * 0.78f, oy + h * 0.62f),
                new PointF(ox + w * 0.66f, oy + h * 0.76f),
                new PointF(ox + w * 0.50f, oy + h * 0.79f),
                new PointF(ox + w * 0.34f, oy + h * 0.76f),
                new PointF(ox + w * 0.22f, oy + h * 0.62f)
            };
            head.AddPolygon(pts);
            using (var white = new SolidBrush(Color.FromArgb(245, 255, 255, 255))) {
                g.FillPath(white, head);
            }
        }
        float eyeR = Math.Max(1.6f, w * 0.055f);
        using (var eyeBrush = new SolidBrush(IsDark ? Color.FromArgb(15, 23, 42) : Brand)) {
            g.FillEllipse(eyeBrush, ox + w * 0.37f - eyeR, oy + h * 0.54f - eyeR, eyeR * 2f, eyeR * 2f);
            g.FillEllipse(eyeBrush, ox + w * 0.63f - eyeR, oy + h * 0.54f - eyeR, eyeR * 2f, eyeR * 2f);
        }
        using (var noseBrush = new SolidBrush(BrandCyan)) {
            float nr = Math.Max(1.3f, w * 0.04f);
            g.FillEllipse(noseBrush, ox + w * 0.50f - nr, oy + h * 0.63f - nr * 0.7f, nr * 2f, nr * 1.4f);
        }
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

    public static void ApplyCaptionToForm(Form form)
    {
        if (form == null || !form.IsHandleCreated) return;
        try {
            int dark = IsDark ? 1 : 0;
            DwmSetWindowAttribute(form.Handle, 20, ref dark, sizeof(int));
            int captionColor = ColorTranslator.ToWin32(IsDark ? BarFill : Surface);
            DwmSetWindowAttribute(form.Handle, 35, ref captionColor, sizeof(int));
            int textColor = ColorTranslator.ToWin32(Ink);
            DwmSetWindowAttribute(form.Handle, 36, ref textColor, sizeof(int));
        } catch {}
    }

    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    private static extern bool DestroyIcon(IntPtr handle);

    public static Icon BuildAppIcon()
    {
        using (var bmp = new Bitmap(32, 32)) {
            using (var g = Graphics.FromImage(bmp)) {
                g.Clear(Color.Transparent);
                PaintNeonCatMark(g, new Rectangle(0, 0, 32, 32), 8f);
            }
            IntPtr hIcon = bmp.GetHicon();
            try {
                using (var temp = Icon.FromHandle(hIcon)) {
                    return (Icon)temp.Clone();
                }
            } finally {
                DestroyIcon(hIcon);
            }
        }
    }
}

internal sealed class ThemeSettingsDialog : Form
{
    private readonly ThemeConfig working;
    private readonly Action<ThemeConfig> onLiveApply;
    private readonly PillButton btnGraphite;
    private readonly PillButton btnObsidian;
    private readonly PillButton btnEmerald;
    private readonly PillButton btnLight;
    private readonly PillButton btnFrostFine;
    private readonly PillButton btnFrostClassic;
    private readonly PillButton btnFrostHeavy;
    private readonly Panel customColorSwatch;
    private readonly TrackBar trGrain;
    private readonly TrackBar trBlur;
    private readonly TrackBar trMilky;
    private readonly TrackBar trGlow;
    private readonly Label lblGrainVal;
    private readonly Label lblBlurVal;
    private readonly Label lblMilkyVal;
    private readonly Label lblGlowVal;
    private readonly List<Panel> swatchPanels = new List<Panel>();
    private readonly List<Label> textLabels = new List<Label>();
    private readonly List<Label> mutedLabels = new List<Label>();
    private readonly List<CardPanel> cards = new List<CardPanel>();
    private readonly Panel outerHost;
    private bool updatingControls;

    private static readonly Color[] CuratedSwatches = new[] {
        Color.FromArgb(148, 163, 184), // 冷灰银
        Color.FromArgb(99, 102, 241),  // 霓虹靛蓝
        Color.FromArgb(16, 185, 129),  // 极夜翡翠
        Color.FromArgb(6, 182, 212),   // 冰川青
        Color.FromArgb(168, 85, 247),  // 霓虹紫
        Color.FromArgb(244, 63, 94),   // 绯红
        Color.FromArgb(245, 158, 11),  // 琥珀金
        Color.FromArgb(59, 130, 246)   // 钴蓝
    };

    public ThemeSettingsDialog(ThemeConfig current, Action<ThemeConfig> onLiveApply)
    {
        this.working = current.Clone();
        this.onLiveApply = onLiveApply;

        Text = "主题与磨砂设置";
        Font = UiTheme.Face(9.2f, false);
        Icon = UiTheme.BuildAppIcon();
        AutoScaleMode = AutoScaleMode.None;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(UiTheme.S(540), UiTheme.S(520));

        outerHost = new Panel { Dock = DockStyle.Fill, Padding = UiTheme.Pad(16) };
        var root = new TableLayoutPanel { ColumnCount = 1, Dock = DockStyle.Fill, BackColor = Color.Transparent, Margin = new Padding(0) };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize)); // Presets card
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize)); // Color card
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); // Frost sliders card
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, UiTheme.S(48))); // Footer buttons

        // 1. Theme Presets Card
        var presetCard = MakeSectionCard("主题配色");
        var presetFlow = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, WrapContents = true, BackColor = Color.Transparent, Margin = UiTheme.Pad(0, 8, 0, 0) };
        btnGraphite = MakePresetPill("黑曜冷灰", () => SelectPreset("graphite"));
        btnObsidian = MakePresetPill("曜石霓虹", () => SelectPreset("obsidian"));
        btnEmerald = MakePresetPill("极夜翡翠", () => SelectPreset("emerald"));
        btnLight = MakePresetPill("经典浅色", () => SelectPreset("light"));
        presetFlow.Controls.Add(btnGraphite);
        presetFlow.Controls.Add(btnObsidian);
        presetFlow.Controls.Add(btnEmerald);
        presetFlow.Controls.Add(btnLight);
        presetCard.Controls.Add(presetFlow);
        presetFlow.BringToFront();
        root.Controls.Add(presetCard, 0, 0);

        // 2. Custom Color Card
        var colorCard = MakeSectionCard("主题光晕与强调色");
        var colorFlow = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, WrapContents = true, BackColor = Color.Transparent, Margin = UiTheme.Pad(0, 8, 0, 0) };
        for (int i = 0; i < CuratedSwatches.Length; i++) {
            Color col = CuratedSwatches[i];
            var dot = new Panel {
                Size = new Size(UiTheme.S(26), UiTheme.S(26)),
                Margin = UiTheme.Pad(0, 4, 8, 4),
                Cursor = Cursors.Hand,
                Tag = col,
                BackColor = Color.Transparent
            };
            dot.Paint += PaintColorDot;
            dot.Click += (s, e) => {
                working.UseCustomAccent = true;
                working.AccentHex = UiTheme.ToHex(col);
                EmitChange();
            };
            swatchPanels.Add(dot);
            colorFlow.Controls.Add(dot);
        }

        customColorSwatch = new Panel {
            Size = new Size(UiTheme.S(26), UiTheme.S(26)),
            Margin = UiTheme.Pad(4, 4, 8, 4),
            Cursor = Cursors.Hand,
            BackColor = Color.Transparent
        };
        customColorSwatch.Paint += (s, e) => {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Color c = UiTheme.ParseHex(working.AccentHex, UiTheme.Brand);
            var r = new RectangleF(2f, 2f, customColorSwatch.Width - 5f, customColorSwatch.Height - 5f);
            using (var b = new SolidBrush(c)) g.FillEllipse(b, r);
            using (var p = new Pen(UiTheme.Ink, 1.5f)) g.DrawEllipse(p, r);
        };
        customColorSwatch.Click += (s, e) => PickCustomColor();

        var pickBtn = new PillButton("自定义调色…", PillStyle.Secondary, 30);
        pickBtn.Margin = UiTheme.Pad(0, 2, 8, 2);
        pickBtn.FitWidth(96);
        pickBtn.Click += (s, e) => PickCustomColor();

        var resetAccentBtn = new PillButton("恢复预设色", PillStyle.Secondary, 30);
        resetAccentBtn.Margin = UiTheme.Pad(0, 2, 0, 2);
        resetAccentBtn.FitWidth(84);
        resetAccentBtn.Click += (s, e) => {
            working.UseCustomAccent = false;
            working.AccentHex = UiTheme.ToHex(UiTheme.DefaultAccentFor(working.GetPresetEnum()));
            EmitChange();
        };

        colorFlow.Controls.Add(customColorSwatch);
        colorFlow.Controls.Add(pickBtn);
        colorFlow.Controls.Add(resetAccentBtn);
        colorCard.Controls.Add(colorFlow);
        colorFlow.BringToFront();
        root.Controls.Add(colorCard, 0, 1);

        // 3. Frost & Sandblasted Grain Controls Card
        var frostCard = MakeSectionCard("磨砂质感与通透度调节");
        var frostBody = new TableLayoutPanel { ColumnCount = 1, Dock = DockStyle.Fill, BackColor = Color.Transparent, Margin = UiTheme.Pad(0, 6, 0, 0) };
        frostBody.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        frostBody.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        frostBody.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        frostBody.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        frostBody.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        frostBody.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var frostPresetFlow = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, WrapContents = true, BackColor = Color.Transparent, Margin = UiTheme.Pad(0, 0, 0, 6) };
        btnFrostFine = MakePresetPill("细腻微磨砂", () => ApplyFrostLevel(9, 22, 6, 50));
        btnFrostClassic = MakePresetPill("经典强磨砂", () => ApplyFrostLevel(16, 32, 9, 65));
        btnFrostHeavy = MakePresetPill("重度冰霜磨砂", () => ApplyFrostLevel(24, 42, 13, 80));
        frostPresetFlow.Controls.Add(btnFrostFine);
        frostPresetFlow.Controls.Add(btnFrostClassic);
        frostPresetFlow.Controls.Add(btnFrostHeavy);
        frostBody.Controls.Add(frostPresetFlow, 0, 0);

        frostBody.Controls.Add(BuildSliderRow("磨砂颗粒感", 0, 30, out trGrain, out lblGrainVal), 0, 1);
        frostBody.Controls.Add(BuildSliderRow("雾化模糊度", 10, 48, out trBlur, out lblBlurVal), 0, 2);
        frostBody.Controls.Add(BuildSliderRow("霜白透光度", 2, 18, out trMilky, out lblMilkyVal), 0, 3);
        frostBody.Controls.Add(BuildSliderRow("背景光晕度", 0, 100, out trGlow, out lblGlowVal), 0, 4);

        trGrain.ValueChanged += (s, e) => { if (!updatingControls) { working.Grain = trGrain.Value; EmitChange(); } };
        trBlur.ValueChanged += (s, e) => { if (!updatingControls) { working.Blur = trBlur.Value; EmitChange(); } };
        trMilky.ValueChanged += (s, e) => { if (!updatingControls) { working.Milky = trMilky.Value; EmitChange(); } };
        trGlow.ValueChanged += (s, e) => { if (!updatingControls) { working.Glow = trGlow.Value; EmitChange(); } };

        frostCard.Controls.Add(frostBody);
        frostBody.BringToFront();
        root.Controls.Add(frostCard, 0, 2);

        // 4. Bottom Action Row
        var footRow = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, BackColor = Color.Transparent, Padding = UiTheme.Pad(0, 10, 0, 0) };
        var okBtn = new PillButton("完成", PillStyle.Primary, 34);
        okBtn.FitWidth(86);
        okBtn.Click += (s, e) => Close();

        var resetAllBtn = new PillButton("恢复默认磨砂黑", PillStyle.Secondary, 34);
        resetAllBtn.Margin = UiTheme.Pad(0, 0, 10, 0);
        resetAllBtn.FitWidth(124);
        resetAllBtn.Click += (s, e) => {
            var def = ThemeConfig.CreateDefault();
            working.Preset = def.Preset;
            working.UseCustomAccent = def.UseCustomAccent;
            working.AccentHex = def.AccentHex;
            working.Grain = def.Grain;
            working.Blur = def.Blur;
            working.Milky = def.Milky;
            working.Glow = def.Glow;
            EmitChange();
        };

        footRow.Controls.Add(okBtn);
        footRow.Controls.Add(resetAllBtn);
        root.Controls.Add(footRow, 0, 3);

        outerHost.Controls.Add(root);
        Controls.Add(outerHost);

        HandleCreated += (s, e) => UiTheme.ApplyCaptionToForm(this);
        SyncUiFromWorking();
        ApplyDialogColors();
    }

    private CardPanel MakeSectionCard(string title)
    {
        var card = new CardPanel {
            Dock = DockStyle.Fill,
            AutoSize = true,
            Padding = UiTheme.Pad(14, 10, 14, 12),
            Margin = UiTheme.Pad(0, 0, 0, 10)
        };
        var lbl = new Label {
            Text = title,
            Font = UiTheme.Face(9.2f, true),
            AutoSize = true,
            Dock = DockStyle.Top,
            BackColor = Color.Transparent
        };
        textLabels.Add(lbl);
        card.Controls.Add(lbl);
        cards.Add(card);
        return card;
    }

    private PillButton MakePresetPill(string text, Action onClick)
    {
        var b = new PillButton(text, PillStyle.Secondary, 30);
        b.Margin = UiTheme.Pad(0, 0, 8, 4);
        b.FitWidth(82);
        b.Click += (s, e) => onClick();
        return b;
    }

    private Control BuildSliderRow(string labelText, int min, int max, out TrackBar bar, out Label valLbl)
    {
        var row = new TableLayoutPanel { ColumnCount = 3, Dock = DockStyle.Top, Height = UiTheme.S(34), BackColor = Color.Transparent, Margin = new Padding(0) };
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, UiTheme.S(86)));
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, UiTheme.S(48)));

        var lbl = new Label {
            Text = labelText, Font = UiTheme.Face(8.8f, false),
            Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, BackColor = Color.Transparent
        };
        mutedLabels.Add(lbl);

        bar = new TrackBar {
            Minimum = min, Maximum = max, TickStyle = TickStyle.None,
            AutoSize = false, Dock = DockStyle.Fill, Height = UiTheme.S(28),
            Margin = UiTheme.Pad(4, 2, 4, 0)
        };

        valLbl = new Label {
            Text = "", Font = UiTheme.Face(8.8f, true),
            Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleRight, BackColor = Color.Transparent
        };
        textLabels.Add(valLbl);

        row.Controls.Add(lbl, 0, 0);
        row.Controls.Add(bar, 1, 0);
        row.Controls.Add(valLbl, 2, 0);
        return row;
    }

    private void PaintColorDot(object sender, PaintEventArgs e)
    {
        var p = sender as Panel;
        if (p == null || !(p.Tag is Color)) return;
        Color col = (Color)p.Tag;
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var r = new RectangleF(2.5f, 2.5f, p.Width - 6f, p.Height - 6f);
        using (var b = new SolidBrush(col)) g.FillEllipse(b, r);
        bool selected = working.UseCustomAccent && String.Equals(working.AccentHex, UiTheme.ToHex(col), StringComparison.OrdinalIgnoreCase);
        using (var pen = new Pen(selected ? UiTheme.Ink : Color.FromArgb(90, 255, 255, 255), selected ? 2f : 1f)) {
            g.DrawEllipse(pen, r);
        }
    }

    private void PickCustomColor()
    {
        using (var cd = new ColorDialog { FullOpen = true, Color = UiTheme.ParseHex(working.AccentHex, UiTheme.Brand) }) {
            if (cd.ShowDialog(this) == DialogResult.OK) {
                working.UseCustomAccent = true;
                working.AccentHex = UiTheme.ToHex(cd.Color);
                EmitChange();
            }
        }
    }

    private void SelectPreset(string preset)
    {
        working.Preset = preset;
        if (!working.UseCustomAccent) {
            working.AccentHex = UiTheme.ToHex(UiTheme.DefaultAccentFor(working.GetPresetEnum()));
        }
        EmitChange();
    }

    private void ApplyFrostLevel(int grain, int blur, int milky, int glow)
    {
        working.Grain = grain;
        working.Blur = blur;
        working.Milky = milky;
        working.Glow = glow;
        EmitChange();
    }

    private void EmitChange()
    {
        working.Clamp();
        working.Save();
        if (onLiveApply != null) onLiveApply(working.Clone());
        SyncUiFromWorking();
        ApplyDialogColors();
    }

    private void SyncUiFromWorking()
    {
        updatingControls = true;
        try {
            var p = working.GetPresetEnum();
            btnGraphite.SetStyleKind(p == ThemePreset.Graphite ? PillStyle.Primary : PillStyle.Secondary);
            btnObsidian.SetStyleKind(p == ThemePreset.Obsidian ? PillStyle.Primary : PillStyle.Secondary);
            btnEmerald.SetStyleKind(p == ThemePreset.Emerald ? PillStyle.Primary : PillStyle.Secondary);
            btnLight.SetStyleKind(p == ThemePreset.Light ? PillStyle.Primary : PillStyle.Secondary);

            bool isFine = working.Grain == 9 && working.Blur == 22 && working.Milky == 6;
            bool isClassic = working.Grain == 16 && working.Blur == 32 && working.Milky == 9;
            bool isHeavy = working.Grain == 24 && working.Blur == 42 && working.Milky == 13;
            btnFrostFine.SetStyleKind(isFine ? PillStyle.Primary : PillStyle.Secondary);
            btnFrostClassic.SetStyleKind(isClassic ? PillStyle.Primary : PillStyle.Secondary);
            btnFrostHeavy.SetStyleKind(isHeavy ? PillStyle.Primary : PillStyle.Secondary);

            trGrain.Value = working.Grain;
            trBlur.Value = working.Blur;
            trMilky.Value = working.Milky;
            trGlow.Value = working.Glow;

            lblGrainVal.Text = working.Grain + "%";
            lblBlurVal.Text = working.Blur + "px";
            lblMilkyVal.Text = working.Milky + "%";
            lblGlowVal.Text = working.Glow + "%";
        } finally {
            updatingControls = false;
        }
    }

    private void ApplyDialogColors()
    {
        BackColor = UiTheme.Canvas;
        ForeColor = UiTheme.Ink;
        outerHost.BackColor = UiTheme.Canvas;
        foreach (var c in cards) {
            c.FillColor = UiTheme.Surface;
            c.BorderColor = UiTheme.Border;
            c.Invalidate();
        }
        foreach (var l in textLabels) l.ForeColor = UiTheme.Ink;
        foreach (var l in mutedLabels) l.ForeColor = UiTheme.Muted;
        trGrain.BackColor = UiTheme.Surface;
        trBlur.BackColor = UiTheme.Surface;
        trMilky.BackColor = UiTheme.Surface;
        trGlow.BackColor = UiTheme.Surface;
        foreach (var sp in swatchPanels) sp.Invalidate();
        customColorSwatch.Invalidate();
        UiTheme.ApplyCaptionToForm(this);
        Invalidate(true);
    }
}
