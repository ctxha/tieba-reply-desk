using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

internal enum PillStyle { Primary, Secondary, Success, Danger, SegmentActive, SegmentIdle }

internal sealed class PillButton : Button
{
    private PillStyle style;
    private bool hovered;
    private bool pressed;
    public int Radius { get; set; }
    public Color CanvasOverride { get; set; }
    public bool UseSegmentTrackBg { get; set; }

    public PillButton(string text, PillStyle style, int logicalHeight)
    {
        this.style = style;
        Radius = UiTheme.S(8);
        CanvasOverride = Color.Transparent;
        Text = text;
        Height = UiTheme.S(logicalHeight);
        AutoSize = false;
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        Font = UiTheme.Face(9f, true);
        Cursor = Cursors.Hand;
        Margin = new Padding(0);
        Padding = UiTheme.Pad(14, 0, 14, 0);
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);
        FitWidth();
    }

    public void SetStyleKind(PillStyle next)
    {
        if (style == next) return;
        style = next;
        Invalidate();
    }

    public void FitWidth(int logicalMinWidth = 76)
    {
        var sz = TextRenderer.MeasureText(Text, Font, new Size(UiTheme.S(480), Height), TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
        Width = Math.Max(UiTheme.S(logicalMinWidth), sz.Width + Padding.Horizontal + UiTheme.S(8));
    }

    protected override void OnMouseEnter(EventArgs e) { hovered = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hovered = false; pressed = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { pressed = true; Invalidate(); } base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { pressed = false; Invalidate(); base.OnMouseUp(e); }
    protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

        if (UseSegmentTrackBg) {
            g.Clear(UiTheme.SegmentTrack);
        } else if (CanvasOverride != Color.Transparent) {
            g.Clear(CanvasOverride);
        } else if (UiTheme.IsDark && UiTheme.PaintParentSlice(g, this, true)) {
            // Blended directly on frosted surface
        } else {
            g.Clear(UiTheme.ResolveBg(this, UiTheme.Surface));
        }

        var rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        Color fill = UiTheme.Surface;
        Color border = UiTheme.BorderStrong;
        Color fg = UiTheme.Ink;
        bool useBrandGradient = false;
        bool topRim = false;

        if (!Enabled) {
            fill = style == PillStyle.SegmentIdle ? Color.Transparent : (UiTheme.IsDark ? Color.FromArgb(40, 255, 255, 255) : UiTheme.SurfaceAlt);
            border = style == PillStyle.SegmentIdle ? Color.Transparent : UiTheme.Border;
            fg = UiTheme.Faint;
        } else {
            switch (style) {
                case PillStyle.Primary:
                    useBrandGradient = !pressed;
                    fill = pressed ? UiTheme.BrandDown : (hovered ? UiTheme.BrandHover : UiTheme.Brand);
                    border = UiTheme.IsDark ? Color.FromArgb(65, 255, 255, 255) : Color.Transparent;
                    fg = Color.White;
                    topRim = UiTheme.IsDark;
                    break;
                case PillStyle.Success:
                    fill = pressed ? UiTheme.EmeraldHover : (hovered ? UiTheme.EmeraldHover : (UiTheme.IsDark ? Color.FromArgb(48, 16, 185, 129) : UiTheme.Emerald));
                    border = UiTheme.IsDark ? Color.FromArgb(95, 110, 231, 183) : Color.Transparent;
                    fg = UiTheme.IsDark ? Color.FromArgb(167, 243, 208) : Color.White;
                    break;
                case PillStyle.Danger:
                    fill = UiTheme.IsDark
                        ? (pressed ? Color.FromArgb(95, 244, 63, 94) : (hovered ? Color.FromArgb(72, 244, 63, 94) : Color.FromArgb(42, 244, 63, 94)))
                        : (pressed ? Color.FromArgb(255, 228, 230) : (hovered ? UiTheme.RoseTint : UiTheme.Surface));
                    border = UiTheme.RoseBorder;
                    fg = UiTheme.Rose;
                    break;
                case PillStyle.SegmentActive:
                    fill = UiTheme.IsDark ? Color.FromArgb(52, 255, 255, 255) : UiTheme.Surface;
                    border = UiTheme.IsDark ? Color.FromArgb(70, 255, 255, 255) : UiTheme.Border;
                    fg = UiTheme.IsDark ? Color.White : UiTheme.Brand;
                    topRim = UiTheme.IsDark;
                    break;
                case PillStyle.SegmentIdle:
                    fill = hovered ? (UiTheme.IsDark ? Color.FromArgb(24, 255, 255, 255) : Color.FromArgb(228, 233, 243)) : Color.Transparent;
                    border = Color.Transparent;
                    fg = hovered ? UiTheme.Ink : UiTheme.Muted;
                    break;
                default:
                    fill = UiTheme.IsDark
                        ? (pressed ? Color.FromArgb(46, 255, 255, 255) : (hovered ? Color.FromArgb(34, 255, 255, 255) : Color.FromArgb(20, 255, 255, 255)))
                        : (pressed ? UiTheme.SegmentTrack : (hovered ? UiTheme.SurfaceAlt : UiTheme.Surface));
                    border = hovered ? UiTheme.BrandBorder : UiTheme.BorderStrong;
                    fg = UiTheme.InkSoft;
                    break;
            }
        }

        using (var path = UiTheme.RoundRect(rect, Radius)) {
            if (useBrandGradient && Enabled) {
                Color c1 = hovered ? UiTheme.BrandHover : UiTheme.Brand;
                Color c2 = hovered ? UiTheme.Mix(UiTheme.BrandCyan, Color.White, 0.1f) : UiTheme.BrandCyan;
                using (var grad = new LinearGradientBrush(rect, c1, c2, 16f)) {
                    g.FillPath(grad, path);
                }
            } else if (fill != Color.Transparent) {
                using (var brush = new SolidBrush(fill)) {
                    g.FillPath(brush, path);
                }
            }
            if (topRim) {
                var oldClip = g.Clip;
                g.SetClip(path, CombineMode.Intersect);
                using (var rim = new Pen(Color.FromArgb(64, 255, 255, 255), 1f)) {
                    g.DrawLine(rim, rect.Left + 2, rect.Top + 1, rect.Right - 2, rect.Top + 1);
                }
                g.Clip = oldClip;
            }
            if (border != Color.Transparent) {
                using (var pen = new Pen(border, 1f)) {
                    g.DrawPath(pen, path);
                }
            }
        }

        TextRenderer.DrawText(g, Text, Font, new Rectangle(0, 0, Width, Height), fg,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
    }
}

internal sealed class CardPanel : Panel
{
    public int Radius { get; set; }
    public Color FillColor { get; set; }
    public Color BorderColor { get; set; }
    public Color AccentStrip { get; set; }
    public bool IsNoticeTint { get; set; }

    public CardPanel()
    {
        Radius = UiTheme.S(12);
        FillColor = Color.Transparent;
        BorderColor = Color.Transparent;
        AccentStrip = Color.Transparent;
        BackColor = Color.Transparent;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw | ControlStyles.UserPaint | ControlStyles.SupportsTransparentBackColor, true);
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        if (!UiTheme.PaintParentSlice(g, this, false)) {
            Color parentBg = UiTheme.ResolveBg(this, UiTheme.Canvas);
            g.Clear(parentBg);
        }

        float sh = UiTheme.Sf(2f);
        var shadowRect = new RectangleF(1f, sh, Width - 2.5f, Height - sh - 1f);
        using (var sp = UiTheme.RoundRect(shadowRect, Radius))
        using (var sb = new SolidBrush(Color.FromArgb(UiTheme.IsDark ? 88 : 14, 0, 0, 0))) {
            g.FillPath(sb, sp);
        }

        var rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - sh - 1.5f);
        using (var path = UiTheme.RoundRect(rect, Radius)) {
            var oldClip = g.Clip;
            g.SetClip(path, CombineMode.Intersect);

            if (UiTheme.IsDark) {
                if (!UiTheme.PaintParentSlice(g, this, true)) {
                    using (var fill = new SolidBrush(FillColor != Color.Transparent ? FillColor : UiTheme.Surface)) {
                        g.FillPath(fill, path);
                    }
                    if (UiTheme.Current.Grain > 0) {
                        using (var tb = new TextureBrush(UiTheme.GetGrainTile(), WrapMode.Tile)) {
                            g.FillRectangle(tb, rect);
                        }
                    }
                }
                if (IsNoticeTint) {
                    using (var tint = new SolidBrush(Color.FromArgb(46, UiTheme.Brand))) {
                        g.FillRectangle(tint, rect);
                    }
                }
                // Matte frosted top-down specular sheen
                int sheenA = Math.Min(46, 12 + UiTheme.Current.Milky * 2);
                using (var sheen = new LinearGradientBrush(
                    new RectangleF(rect.X, rect.Y, Math.Max(1f, rect.Width), Math.Max(2f, rect.Height * 0.55f)),
                    Color.FromArgb(sheenA, 255, 255, 255),
                    Color.FromArgb(0, 255, 255, 255), 90f)) {
                    g.FillRectangle(sheen, rect.X, rect.Y, rect.Width, rect.Height * 0.55f);
                }
            } else {
                Color useFill = IsNoticeTint ? UiTheme.BrandTint : (FillColor != Color.Transparent ? FillColor : UiTheme.Surface);
                using (var fill = new SolidBrush(useFill)) {
                    g.FillPath(fill, path);
                }
            }

            if (AccentStrip != Color.Transparent) {
                using (var ab = new SolidBrush(AccentStrip)) {
                    g.FillRectangle(ab, 0, 0, Width, Math.Max(3, UiTheme.S(3)));
                }
            }
            g.Clip = oldClip;

            Color useBorder = IsNoticeTint ? UiTheme.BrandBorder : (BorderColor != Color.Transparent ? BorderColor : UiTheme.Border);
            using (var pen = new Pen(useBorder, 1f)) {
                g.DrawPath(pen, path);
            }
            if (UiTheme.IsDark) {
                // Crisp frosted inner highlight along top edge
                var innerTop = new RectangleF(rect.X + 1f, rect.Y + 1f, Math.Max(1f, rect.Width - 2f), Math.Max(1f, rect.Height - 2f));
                using (var ip = UiTheme.RoundRect(innerTop, Math.Max(1f, Radius - 1f)))
                using (var rimPen = new Pen(Color.FromArgb(Math.Min(70, 20 + UiTheme.Current.Milky * 2), 255, 255, 255), 1f)) {
                    g.DrawPath(rimPen, ip);
                }
            }
        }
    }
}

internal sealed class RoundedInput : Panel
{
    public readonly TextBox Inner;
    private bool focused;
    public int Radius { get; set; }

    public RoundedInput(TextBox box, int logicalHeight, float fontSize)
    {
        Inner = box;
        Radius = UiTheme.S(8);
        Height = UiTheme.S(logicalHeight);
        BackColor = UiTheme.SurfaceAlt;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);

        Inner.BorderStyle = BorderStyle.None;
        Inner.BackColor = UiTheme.SurfaceAlt;
        Inner.ForeColor = UiTheme.Ink;
        Inner.Font = UiTheme.Face(fontSize, false);
        Inner.GotFocus += (s, e) => { focused = true; SyncTheme(); };
        Inner.LostFocus += (s, e) => { focused = false; SyncTheme(); };
        Controls.Add(Inner);
        Click += (s, e) => Inner.Focus();
        Resize += (s, e) => PositionInner();
        PositionInner();
    }

    public void SyncTheme()
    {
        Color bg = focused ? (UiTheme.IsDark ? UiTheme.Surface : UiTheme.Surface) : UiTheme.SurfaceAlt;
        BackColor = bg;
        Inner.BackColor = bg;
        Inner.ForeColor = UiTheme.Ink;
        Invalidate();
    }

    private void PositionInner()
    {
        int padX = UiTheme.S(12);
        int th = Inner.PreferredHeight;
        int y = Math.Max(UiTheme.S(3), (Height - th) / 2);
        Inner.SetBounds(padX, y, Math.Max(UiTheme.S(24), Width - padX * 2), th);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        if (!(UiTheme.IsDark && UiTheme.PaintParentSlice(g, this, true))) {
            g.Clear(UiTheme.ResolveBg(this, UiTheme.Surface));
        }

        var rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        using (var path = UiTheme.RoundRect(rect, Radius)) {
            using (var fill = new SolidBrush(focused ? UiTheme.Surface : UiTheme.SurfaceAlt)) {
                g.FillPath(fill, path);
            }
            using (var pen = new Pen(focused ? UiTheme.Brand : UiTheme.BorderStrong, focused ? Math.Max(1.5f, UiTheme.Sf(1.5f)) : 1f)) {
                g.DrawPath(pen, path);
            }
        }
    }
}

internal sealed class BadgeLabel : Label
{
    public Color FillColor { get; set; }
    public Color BorderColor { get; set; }

    public BadgeLabel(string text, Color fg, Color fill, Color border)
    {
        Text = text;
        ForeColor = fg;
        FillColor = fill;
        BorderColor = border;
        Font = UiTheme.Face(8.2f, true);
        AutoSize = false;
        TextAlign = ContentAlignment.MiddleCenter;
        var sz = TextRenderer.MeasureText(text, Font, new Size(UiTheme.S(320), UiTheme.S(40)), TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
        Size = new Size(sz.Width + UiTheme.S(16), Math.Max(UiTheme.S(22), sz.Height + UiTheme.S(6)));
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        if (!(UiTheme.IsDark && UiTheme.PaintParentSlice(g, this, true))) {
            g.Clear(UiTheme.ResolveBg(this, UiTheme.Surface));
        }

        var rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        using (var path = UiTheme.RoundRect(rect, Height / 2f)) {
            using (var fill = new SolidBrush(FillColor)) g.FillPath(fill, path);
            using (var pen = new Pen(BorderColor, 1f)) g.DrawPath(pen, path);
        }
        TextRenderer.DrawText(g, Text, Font, new Rectangle(0, 0, Width, Height), ForeColor,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
    }
}

internal sealed class DeskWindow : Form, IFrostedBackdropHost
{
    const string MissingForumLabel = "（吧名缺失）";
    const string RepoUrl = "https://github.com/ctxha/tieba-reply-desk";
    readonly TextBox target = new TextBox();
    readonly TextBox search = new TextBox();
    readonly ComboBox sortBox = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat };
    readonly ComboBox forum = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat };
    readonly CheckBox grades = new CheckBox { Text = "核验作者吧等级", Checked = true, AutoSize = true, Cursor = Cursors.Hand };
    readonly CheckBox onlyMissing = new CheckBox { Text = "仅缺等级", AutoSize = true, Anchor = AnchorStyles.Left, Cursor = Cursors.Hand };
    readonly PillButton start = new PillButton("开始采集", PillStyle.Primary, 36);
    readonly PillButton stop = new PillButton("停止", PillStyle.Danger, 36);
    readonly PillButton themeBtn = new PillButton("主题设置", PillStyle.Secondary, 34);
    readonly PillButton noticeBtn = new PillButton("开源公告", PillStyle.Secondary, 34);
    readonly PillButton import = new PillButton("打开 CSV", PillStyle.Secondary, 34);
    readonly PillButton enrich = new PillButton("从明细补查等级", PillStyle.Secondary, 34);
    readonly PillButton excel = new PillButton("导出 Excel", PillStyle.Success, 36);
    readonly PillButton byForum = new PillButton("按吧汇总", PillStyle.SegmentActive, 30) { Radius = UiTheme.S(7), UseSegmentTrackBg = true };
    readonly PillButton byPost = new PillButton("发言明细", PillStyle.SegmentIdle, 30) { Radius = UiTheme.S(7), UseSegmentTrackBg = true };
    readonly PillButton chTiebaId = new PillButton("贴吧 ID", PillStyle.SegmentActive, 26) { Radius = UiTheme.S(6), UseSegmentTrackBg = true };
    readonly PillButton chHomeLink = new PillButton("主页链接", PillStyle.SegmentIdle, 26) { Radius = UiTheme.S(6), UseSegmentTrackBg = true };
    readonly PillButton chUsername = new PillButton("用户名", PillStyle.SegmentIdle, 26) { Radius = UiTheme.S(6), UseSegmentTrackBg = true };
    readonly Label inputHint = LabelFor("可直接粘贴含数字贴吧 ID 的文本，自动提取数字", 8.5f, false, UiTheme.Muted);
    readonly Label status = LabelFor("就绪 — 输入贴吧主页、贴吧 ID 或用户名即可开始极速采集", 9.5f, false, UiTheme.InkSoft);
    readonly Label total = Metric(UiTheme.Ink);
    readonly Label forums = Metric(UiTheme.Ink);
    readonly Label found = Metric(UiTheme.Emerald);
    readonly Label missing = Metric(UiTheme.Amber);
    readonly Label rateBadge = LabelFor("", 8.5f, true, UiTheme.Emerald);
    readonly DataGridView table = new DataGridView();
    readonly Panel resultHost = new Panel { Dock = DockStyle.Fill, BackColor = UiTheme.Surface };
    readonly Label empty = LabelFor("输入贴吧主页或用户名开始采集，也可以打开已有 CSV。", 10.2f, false, UiTheme.Muted);
    readonly Panel statusDot = new Panel { Size = new Size(UiTheme.S(10), UiTheme.S(10)), BackColor = Color.Transparent, Margin = UiTheme.Pad(0, 0, 8, 0) };
    readonly Panel busyRail = new Panel { Dock = DockStyle.Top, Height = Math.Max(2, UiTheme.S(2)), BackColor = UiTheme.Border };
    readonly System.Windows.Forms.Timer pulseTimer = new System.Windows.Forms.Timer { Interval = 36 };
    readonly List<string[]> data = new List<string[]>();
    readonly List<Label> inkLabels = new List<Label>();
    readonly List<Label> softLabels = new List<Label>();
    readonly List<Label> mutedLabels = new List<Label>();
    readonly List<Label> faintLabels = new List<Label>();
    readonly List<LinkLabel> linkLabels = new List<LinkLabel>();
    readonly List<CardPanel> kpiCards = new List<CardPanel>();
    readonly List<RoundedInput> roundedInputs = new List<RoundedInput>();
    Panel topHostRef;
    Panel footRef;
    Panel toolbarWrapRef;
    Panel chTrackRef;
    Panel segTrackRef;
    Panel sortWrapRef;
    Panel comboWrapRef;
    BadgeLabel neonBadgeRef;
    BadgeLabel noticeTagRef;
    Bitmap rawBackdrop;
    Bitmap frostedBackdrop;
    Size backdropSize = Size.Empty;
    List<ForumView> groups = new List<ForumView>();
    List<string[]> filtered = new List<string[]>();
    List<ForumView> visibleGroups = new List<ForumView>();
    bool detail, refreshing, closeAfterCancel, isBusy;
    SearchChannel searchChannel = SearchChannel.TiebaId;
    ForumSortMode sortMode = ForumSortMode.ByLevel;
    bool hasSavedForumPos;
    int savedForumTopRow = -1;
    string savedForumAnchor;
    string savedForumSelected;
    int hoverRow = -1;
    int pulsePos = 0;
    Color dotColor = UiTheme.Emerald;
    CancellationTokenSource active;
    string fileLabel = "";

    static Label LabelFor(string text, float size, bool bold, Color? color = null)
    {
        return new Label {
            Text = text, Font = UiTheme.Face(size, bold),
            ForeColor = color ?? UiTheme.Ink, AutoSize = true,
            Anchor = AnchorStyles.Left, Margin = new Padding(0), BackColor = Color.Transparent
        };
    }

    static Label Metric(Color color)
    {
        return LabelFor("0", 20f, true, color);
    }

    static FlowLayoutPanel Flow()
    {
        return new FlowLayoutPanel {
            AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = false, Margin = new Padding(0), Anchor = AnchorStyles.Left, BackColor = Color.Transparent
        };
    }

    static TableLayoutPanel MakeLayout(int cols, params float[] pct)
    {
        var t = new TableLayoutPanel { ColumnCount = cols, Dock = DockStyle.Fill, Margin = new Padding(0), Padding = new Padding(0), BackColor = Color.Transparent };
        foreach (float p in pct) t.ColumnStyles.Add(p == 0 ? new ColumnStyle(SizeType.AutoSize) : new ColumnStyle(SizeType.Percent, p));
        return t;
    }

    static void RowHeight(TableLayoutPanel t, int logicalHeight)
    {
        t.RowStyles.Add(logicalHeight == 0
            ? new RowStyle(SizeType.Percent, 100)
            : new RowStyle(SizeType.Absolute, UiTheme.S(logicalHeight)));
    }

    static void RowAuto(TableLayoutPanel t)
    {
        t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
    }

    void SetStatus(string text, Color? stateColor = null)
    {
        if (IsDisposed) return;
        if (InvokeRequired) {
            try { BeginInvoke((Action)(() => SetStatus(text, stateColor))); } catch (ObjectDisposedException) {}
            return;
        }
        status.Text = text;
        if (stateColor.HasValue) {
            dotColor = stateColor.Value;
            statusDot.Invalidate();
        }
    }

    [DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr p, string text);

    static void Cue(TextBox box, string text) { SendMessage(box.Handle, 0x1501, new IntPtr(1), text); }

    void ApplyModernCaption()
    {
        UiTheme.ApplyCaptionToForm(this);
    }

    void EnsureBackdrop(bool force)
    {
        Size sz = ClientSize;
        if (sz.Width < 32 || sz.Height < 32) return;
        if (!force && rawBackdrop != null && frostedBackdrop != null && backdropSize == sz) return;
        if (rawBackdrop != null) { rawBackdrop.Dispose(); rawBackdrop = null; }
        if (frostedBackdrop != null) { frostedBackdrop.Dispose(); frostedBackdrop = null; }
        backdropSize = sz;
        UiTheme.BuildBackdropPair(sz, out rawBackdrop, out frostedBackdrop);
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        if (UiTheme.IsDark) {
            EnsureBackdrop(false);
            if (rawBackdrop != null) {
                e.Graphics.DrawImageUnscaled(rawBackdrop, 0, 0);
                return;
            }
        }
        e.Graphics.Clear(UiTheme.Canvas);
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        if (WindowState != FormWindowState.Minimized && UiTheme.IsDark) {
            EnsureBackdrop(true);
            Invalidate(true);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) {
            if (rawBackdrop != null) { rawBackdrop.Dispose(); rawBackdrop = null; }
            if (frostedBackdrop != null) { frostedBackdrop.Dispose(); frostedBackdrop = null; }
        }
        base.Dispose(disposing);
    }

    public bool PaintFrostedBackground(Graphics g, Control child, bool frosted)
    {
        if (!UiTheme.IsDark) return false;
        EnsureBackdrop(false);
        Bitmap src = frosted ? frostedBackdrop : rawBackdrop;
        if (src == null || child == null) return false;
        Point offset = Point.Empty;
        for (Control c = child; c != null && c != this; c = c.Parent) {
            offset.X += c.Left;
            offset.Y += c.Top;
        }
        g.DrawImage(src, new Rectangle(0, 0, child.Width, child.Height),
            new Rectangle(offset.X, offset.Y, child.Width, child.Height), GraphicsUnit.Pixel);
        return true;
    }

    void ApplyTheme(ThemeConfig cfg)
    {
        UiTheme.Apply(cfg);
        EnsureBackdrop(true);

        BackColor = UiTheme.Canvas;
        ForeColor = UiTheme.Ink;
        if (topHostRef != null) topHostRef.BackColor = UiTheme.IsDark ? Color.Transparent : UiTheme.Surface;
        if (footRef != null) footRef.BackColor = UiTheme.IsDark ? Color.Transparent : UiTheme.Surface;
        if (toolbarWrapRef != null) toolbarWrapRef.BackColor = UiTheme.IsDark ? Color.Transparent : UiTheme.Surface;
        if (chTrackRef != null) chTrackRef.BackColor = UiTheme.IsDark ? Color.Transparent : UiTheme.Surface;
        if (segTrackRef != null) segTrackRef.BackColor = UiTheme.IsDark ? Color.Transparent : UiTheme.Surface;
        if (sortWrapRef != null) sortWrapRef.BackColor = UiTheme.IsDark ? Color.Transparent : UiTheme.Surface;
        if (comboWrapRef != null) comboWrapRef.BackColor = UiTheme.IsDark ? Color.Transparent : UiTheme.Surface;

        if (neonBadgeRef != null) {
            neonBadgeRef.ForeColor = UiTheme.BrandText;
            neonBadgeRef.FillColor = UiTheme.BrandTint;
            neonBadgeRef.BorderColor = UiTheme.BrandBorder;
        }
        if (noticeTagRef != null) {
            noticeTagRef.ForeColor = UiTheme.BrandText;
            noticeTagRef.FillColor = UiTheme.IsDark ? UiTheme.BrandTint : UiTheme.Surface;
            noticeTagRef.BorderColor = UiTheme.BrandBorder;
        }

        foreach (var l in inkLabels) l.ForeColor = UiTheme.Ink;
        foreach (var l in softLabels) l.ForeColor = UiTheme.InkSoft;
        foreach (var l in mutedLabels) l.ForeColor = UiTheme.Muted;
        foreach (var l in faintLabels) l.ForeColor = UiTheme.Faint;
        foreach (var lnk in linkLabels) {
            lnk.LinkColor = UiTheme.BrandText;
            lnk.ActiveLinkColor = UiTheme.Brand;
            lnk.VisitedLinkColor = UiTheme.BrandText;
        }

        total.ForeColor = UiTheme.Ink;
        forums.ForeColor = UiTheme.Ink;
        found.ForeColor = UiTheme.Emerald;
        rateBadge.ForeColor = UiTheme.Emerald;
        int missNum = data.Count - groups.Sum(g => g.Graded);
        missing.ForeColor = missNum > 0 ? UiTheme.Amber : UiTheme.Faint;

        if (kpiCards.Count == 4) {
            kpiCards[0].AccentStrip = UiTheme.Brand;
            kpiCards[1].AccentStrip = UiTheme.BrandCyan;
            kpiCards[2].AccentStrip = UiTheme.Emerald;
            kpiCards[3].AccentStrip = UiTheme.Amber;
        }

        grades.ForeColor = UiTheme.InkSoft;
        grades.BackColor = Color.Transparent;
        onlyMissing.ForeColor = UiTheme.InkSoft;
        onlyMissing.BackColor = Color.Transparent;

        foreach (var ri in roundedInputs) ri.SyncTheme();

        sortBox.BackColor = UiTheme.IsDark ? UiTheme.SurfaceAlt : UiTheme.Surface;
        sortBox.ForeColor = UiTheme.Ink;
        forum.BackColor = UiTheme.IsDark ? UiTheme.SurfaceAlt : UiTheme.Surface;
        forum.ForeColor = UiTheme.Ink;

        resultHost.BackColor = UiTheme.Surface;
        empty.BackColor = UiTheme.Surface;
        empty.ForeColor = UiTheme.Muted;
        busyRail.BackColor = UiTheme.Border;

        table.BackgroundColor = UiTheme.Surface;
        table.GridColor = UiTheme.Divider;
        table.ColumnHeadersDefaultCellStyle.BackColor = UiTheme.SurfaceAlt;
        table.ColumnHeadersDefaultCellStyle.ForeColor = UiTheme.Muted;
        table.DefaultCellStyle.ForeColor = UiTheme.Ink;
        table.DefaultCellStyle.BackColor = UiTheme.Surface;
        table.DefaultCellStyle.SelectionBackColor = UiTheme.SurfaceSelect;
        table.DefaultCellStyle.SelectionForeColor = UiTheme.Ink;
        table.AlternatingRowsDefaultCellStyle.BackColor = UiTheme.TableRowAlt;

        UpdateChannelHint();
        ApplyModernCaption();
        Invalidate(true);
    }

    void ShowThemeDialog()
    {
        using (var dlg = new ThemeSettingsDialog(UiTheme.Current, cfg => ApplyTheme(cfg))) {
            dlg.ShowDialog(this);
        }
    }

    static void EnableDoubleBuffer(Control c)
    {
        var prop = typeof(Control).GetProperty("DoubleBuffered", BindingFlags.Instance | BindingFlags.NonPublic);
        if (prop != null) prop.SetValue(c, true, null);
    }

    public DeskWindow()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        Text = "贴吧回复工作台 · 氖猫优化版";
        Font = UiTheme.Face(9.5f, false);
        ForeColor = UiTheme.Ink;
        BackColor = UiTheme.Canvas;
        Icon = UiTheme.BuildAppIcon();
        AutoScaleMode = AutoScaleMode.None;
        StartPosition = FormStartPosition.CenterScreen;
        KeyPreview = true;

        var work = Screen.PrimaryScreen.WorkingArea;
        int initW = Math.Min(UiTheme.S(1100), Math.Max(UiTheme.S(860), work.Width - UiTheme.S(48)));
        int initH = Math.Min(UiTheme.S(748), Math.Max(UiTheme.S(600), work.Height - UiTheme.S(48)));
        ClientSize = new Size(initW, initH);
        MinimumSize = new Size(Math.Min(UiTheme.S(920), initW), Math.Min(UiTheme.S(640), initH));

        var root = MakeLayout(1, 100);
        RowHeight(root, 78);
        RowHeight(root, 0);
        RowHeight(root, 44);
        Controls.Add(root);

        // === Top Header ===
        var topHost = new Panel { Dock = DockStyle.Fill, BackColor = Color.Transparent, Margin = new Padding(0) };
        EnableDoubleBuffer(topHost);
        topHostRef = topHost;
        topHost.Paint += (s, e) => {
            if (UiTheme.IsDark) {
                PaintFrostedBackground(e.Graphics, topHost, true);
                using (var b = new SolidBrush(Color.FromArgb(45, 0, 0, 0))) {
                    e.Graphics.FillRectangle(b, 0, 0, topHost.Width, topHost.Height);
                }
            } else {
                e.Graphics.Clear(UiTheme.Surface);
            }
            using (var pen = new Pen(UiTheme.Border, 1f))
                e.Graphics.DrawLine(pen, 0, topHost.Height - 1, topHost.Width, topHost.Height - 1);
        };
        var top = MakeLayout(2, 100, 0);
        top.Padding = UiTheme.Pad(24, 0, 24, 0);

        var brandRow = Flow();
        brandRow.Anchor = AnchorStyles.Left;
        var mark = new Panel { Size = new Size(UiTheme.S(42), UiTheme.S(42)), Margin = UiTheme.Pad(0, 0, 14, 0), BackColor = Color.Transparent, Anchor = AnchorStyles.Left };
        mark.Paint += (s, e) => UiTheme.PaintNeonCatMark(e.Graphics, new Rectangle(0, 0, mark.Width, mark.Height), UiTheme.Sf(10f));
        brandRow.Controls.Add(mark);

        var titleStack = MakeLayout(1, 100);
        titleStack.AutoSize = true;
        titleStack.Dock = DockStyle.None;
        titleStack.Anchor = AnchorStyles.Left;
        RowAuto(titleStack);
        RowAuto(titleStack);

        var titleLine = Flow();
        titleLine.Margin = UiTheme.Pad(0, 0, 0, 3);
        var nameLabel = LabelFor("贴吧回复工作台", 13.5f, true, UiTheme.Ink);
        nameLabel.Margin = UiTheme.Pad(0, 0, 10, 0);
        inkLabels.Add(nameLabel);
        var neonBadge = new BadgeLabel("氖猫优化版", UiTheme.BrandText, UiTheme.BrandTint, UiTheme.BrandBorder);
        neonBadge.Anchor = AnchorStyles.Left;
        neonBadgeRef = neonBadge;
        titleLine.Controls.Add(nameLabel);
        titleLine.Controls.Add(neonBadge);

        var subLabel = LabelFor("免费开源 · 同吧等级极速复用 · 公开原帖核验 · Excel 工作簿导出", 8.5f, false, UiTheme.Muted);
        mutedLabels.Add(subLabel);
        titleStack.Controls.Add(titleLine, 0, 0);
        titleStack.Controls.Add(subLabel, 0, 1);
        brandRow.Controls.Add(titleStack);

        var topActions = Flow();
        topActions.Anchor = AnchorStyles.Right;
        themeBtn.Margin = UiTheme.Pad(0, 0, 10, 0);
        themeBtn.FitWidth(88);
        noticeBtn.Margin = UiTheme.Pad(0, 0, 10, 0);
        noticeBtn.FitWidth(88);
        import.Margin = UiTheme.Pad(0, 0, 10, 0);
        import.FitWidth(88);
        enrich.FitWidth(124);
        topActions.Controls.Add(themeBtn);
        topActions.Controls.Add(noticeBtn);
        topActions.Controls.Add(import);
        topActions.Controls.Add(enrich);

        top.Controls.Add(brandRow, 0, 0);
        top.Controls.Add(topActions, 1, 0);
        topHost.Controls.Add(top);
        root.Controls.Add(topHost, 0, 0);

        // === Main Content Body ===
        var body = MakeLayout(1, 100);
        body.Padding = UiTheme.Pad(22, 12, 22, 12);
        RowHeight(body, 46);
        RowHeight(body, 118);
        RowHeight(body, 104);
        RowHeight(body, 0);
        root.Controls.Add(body, 0, 1);

        // --- Free & Anti-Scam Notice Strip ---
        var noticeBar = new CardPanel {
            Dock = DockStyle.Fill, IsNoticeTint = true,
            Radius = UiTheme.S(10), Margin = UiTheme.Pad(0, 0, 0, 10), Padding = UiTheme.Pad(14, 0, 14, 0)
        };
        var noticeLayout = MakeLayout(4, 0, 100, 0, 0);
        var noticeTag = new BadgeLabel("免费开源 · 谨防受骗", UiTheme.BrandText, UiTheme.IsDark ? UiTheme.BrandTint : UiTheme.Surface, UiTheme.BrandBorder);
        noticeTag.Anchor = AnchorStyles.Left;
        noticeTag.Margin = UiTheme.Pad(0, 0, 10, 0);
        noticeTagRef = noticeTag;
        var noticeMsg = LabelFor("付费购买请立即退款举报；仅限公开数据备份学习，严禁开盒/人肉/网暴等违法行为 · 官方开源：", 8.5f, false, UiTheme.InkSoft);
        noticeMsg.AutoEllipsis = true;
        noticeMsg.AutoSize = false;
        noticeMsg.Dock = DockStyle.Fill;
        noticeMsg.TextAlign = ContentAlignment.MiddleLeft;
        softLabels.Add(noticeMsg);
        var repoLink = new LinkLabel {
            Text = RepoUrl, Font = UiTheme.Face(8.5f, true), AutoSize = true,
            LinkColor = UiTheme.BrandText, ActiveLinkColor = UiTheme.Brand, VisitedLinkColor = UiTheme.BrandText,
            LinkBehavior = LinkBehavior.HoverUnderline, Anchor = AnchorStyles.Left,
            Margin = UiTheme.Pad(6, 0, 10, 0), BackColor = Color.Transparent, Cursor = Cursors.Hand
        };
        repoLink.LinkClicked += (s, e) => OpenRepoUrl();
        linkLabels.Add(repoLink);
        var moreNotice = new LinkLabel {
            Text = "完整声明", Font = UiTheme.Face(8.5f, true), AutoSize = true,
            LinkColor = UiTheme.BrandText, ActiveLinkColor = UiTheme.Brand, VisitedLinkColor = UiTheme.BrandText,
            LinkBehavior = LinkBehavior.HoverUnderline, Anchor = AnchorStyles.Right,
            Margin = new Padding(0), BackColor = Color.Transparent, Cursor = Cursors.Hand
        };
        moreNotice.LinkClicked += (s, e) => ShowNoticeDialog();
        linkLabels.Add(moreNotice);
        noticeLayout.Controls.Add(noticeTag, 0, 0);
        noticeLayout.Controls.Add(noticeMsg, 1, 0);
        noticeLayout.Controls.Add(repoLink, 2, 0);
        noticeLayout.Controls.Add(moreNotice, 3, 0);
        noticeBar.Controls.Add(noticeLayout);
        body.Controls.Add(noticeBar, 0, 0);

        // --- Card 1: Collect Input Card ---
        var collectCard = new CardPanel { Dock = DockStyle.Fill, Margin = UiTheme.Pad(0, 0, 0, 12), Padding = UiTheme.Pad(18, 12, 18, 14) };
        var collect = MakeLayout(4, 100, 0, 0, 0);
        RowAuto(collect);
        RowHeight(collect, 0);

        var collectHeader = MakeLayout(3, 0, 0, 100);
        collectHeader.AutoSize = true;
        collectHeader.Dock = DockStyle.Top;
        collectHeader.Margin = UiTheme.Pad(0, 0, 0, 8);
        var targetTitle = LabelFor("目标账号", 9.5f, true, UiTheme.Ink);
        targetTitle.Margin = UiTheme.Pad(0, 0, 10, 0);
        inkLabels.Add(targetTitle);
        collectHeader.Controls.Add(targetTitle, 0, 0);

        chTiebaId.Font = UiTheme.Face(8.5f, true);
        chHomeLink.Font = UiTheme.Face(8.5f, true);
        chUsername.Font = UiTheme.Face(8.5f, true);
        chTiebaId.Padding = UiTheme.Pad(10, 0, 10, 0);
        chHomeLink.Padding = UiTheme.Pad(10, 0, 10, 0);
        chUsername.Padding = UiTheme.Pad(10, 0, 10, 0);
        chTiebaId.FitWidth(66);
        chHomeLink.FitWidth(72);
        chUsername.FitWidth(62);
        int chPad = UiTheme.S(2);
        int chGap = UiTheme.S(2);
        int chH = UiTheme.S(30);
        int chBtnH = chH - chPad * 2;
        int chTrackW = chTiebaId.Width + chHomeLink.Width + chUsername.Width + chPad * 2 + chGap * 2;
        var chTrack = new Panel {
            Height = chH, Width = chTrackW,
            Margin = UiTheme.Pad(0, 0, 12, 0), BackColor = Color.Transparent, Anchor = AnchorStyles.Left
        };
        EnableDoubleBuffer(chTrack);
        chTrackRef = chTrack;
        chTrack.Paint += (s, e) => {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            if (!(UiTheme.IsDark && PaintFrostedBackground(e.Graphics, chTrack, true))) {
                e.Graphics.Clear(UiTheme.Surface);
            }
            using (var path = UiTheme.RoundRect(new RectangleF(0.5f, 0.5f, chTrack.Width - 1.5f, chTrack.Height - 1.5f), UiTheme.Sf(8f))) {
                using (var brush = new SolidBrush(UiTheme.SegmentTrack)) e.Graphics.FillPath(brush, path);
                if (UiTheme.IsDark) {
                    using (var pen = new Pen(UiTheme.Border, 1f)) e.Graphics.DrawPath(pen, path);
                }
            }
        };
        int cx = chPad;
        chTiebaId.SetBounds(cx, chPad, chTiebaId.Width, chBtnH); cx += chTiebaId.Width + chGap;
        chHomeLink.SetBounds(cx, chPad, chHomeLink.Width, chBtnH); cx += chHomeLink.Width + chGap;
        chUsername.SetBounds(cx, chPad, chUsername.Width, chBtnH);
        chTrack.Controls.Add(chTiebaId);
        chTrack.Controls.Add(chHomeLink);
        chTrack.Controls.Add(chUsername);
        collectHeader.Controls.Add(chTrack, 1, 0);

        inputHint.Margin = UiTheme.Pad(0, 1, 0, 0);
        inputHint.AutoEllipsis = true;
        inputHint.AutoSize = false;
        inputHint.Dock = DockStyle.Fill;
        inputHint.TextAlign = ContentAlignment.MiddleLeft;
        collectHeader.Controls.Add(inputHint, 2, 0);
        collect.Controls.Add(collectHeader, 0, 0);
        collect.SetColumnSpan(collectHeader, 4);

        var targetWrap = new RoundedInput(target, 36, 9.8f);
        roundedInputs.Add(targetWrap);
        targetWrap.Anchor = AnchorStyles.Left | AnchorStyles.Right;
        targetWrap.Margin = UiTheme.Pad(0, 2, 14, 0);
        target.AccessibleName = "贴吧主页、贴吧 ID 或用户名";

        grades.Anchor = AnchorStyles.Left;
        grades.Font = UiTheme.Face(9.2f, false);
        grades.ForeColor = UiTheme.InkSoft;
        grades.BackColor = Color.Transparent;
        grades.Margin = UiTheme.Pad(0, 2, 14, 0);

        start.Anchor = AnchorStyles.Left;
        start.Margin = UiTheme.Pad(0, 2, 8, 0);
        start.FitWidth(100);

        stop.Anchor = AnchorStyles.Left;
        stop.Margin = UiTheme.Pad(0, 2, 0, 0);
        stop.FitWidth(74);

        collect.Controls.Add(targetWrap, 0, 1);
        collect.Controls.Add(grades, 1, 1);
        collect.Controls.Add(start, 2, 1);
        collect.Controls.Add(stop, 3, 1);
        collectCard.Controls.Add(collect);
        body.Controls.Add(collectCard, 0, 1);

        // --- Card 2: KPI Metric Cards ---
        var stats = MakeLayout(4, 25, 25, 25, 25);
        stats.Margin = UiTheme.Pad(0, 0, 0, 12);
        var labels = new[] { "公开回复", "涉及贴吧", "有等级的回复", "缺等级的回复" };
        var numbers = new[] { total, forums, found, missing };
        var accents = new[] { UiTheme.Brand, UiTheme.BrandCyan, UiTheme.Emerald, UiTheme.Amber };

        for (int i = 0; i < 4; i++) {
            var card = new CardPanel {
                Dock = DockStyle.Fill, AccentStrip = accents[i],
                Padding = UiTheme.Pad(16, 12, 14, 10),
                Margin = UiTheme.Pad(i == 0 ? 0 : 6, 0, i == 3 ? 0 : 6, 0)
            };
            kpiCards.Add(card);
            var inner = MakeLayout(1, 100);
            RowAuto(inner);
            RowHeight(inner, 0);

            if (i == 2) {
                var capRow = MakeLayout(2, 100, 0);
                capRow.AutoSize = true;
                capRow.Dock = DockStyle.Top;
                capRow.Margin = UiTheme.Pad(0, 0, 0, 4);
                var cap = LabelFor(labels[i], 9f, false, UiTheme.Muted);
                mutedLabels.Add(cap);
                capRow.Controls.Add(cap, 0, 0);
                rateBadge.Anchor = AnchorStyles.Right;
                capRow.Controls.Add(rateBadge, 1, 0);
                inner.Controls.Add(capRow, 0, 0);
            } else {
                var cap = LabelFor(labels[i], 9f, false, UiTheme.Muted);
                cap.Margin = UiTheme.Pad(0, 0, 0, 4);
                mutedLabels.Add(cap);
                inner.Controls.Add(cap, 0, 0);
            }
            inner.Controls.Add(numbers[i], 0, 1);
            card.Controls.Add(inner);
            stats.Controls.Add(card, i, 0);
        }
        body.Controls.Add(stats, 0, 2);

        // --- Card 3: Unified Toolbar + Table Workspace Card ---
        var dataCard = new CardPanel { Dock = DockStyle.Fill, Padding = UiTheme.Pad(2, 6, 2, 8), Margin = new Padding(0) };
        var dataLayout = MakeLayout(1, 100);
        RowHeight(dataLayout, 64);
        RowHeight(dataLayout, 0);

        // Integrated Toolbar inside dataCard
        var toolbarWrap = new Panel { Dock = DockStyle.Fill, BackColor = Color.Transparent, Padding = UiTheme.Pad(16, 10, 16, 10) };
        EnableDoubleBuffer(toolbarWrap);
        toolbarWrapRef = toolbarWrap;
        toolbarWrap.Paint += (s, e) => {
            using (var pen = new Pen(UiTheme.Border, 1f))
                e.Graphics.DrawLine(pen, 0, toolbarWrap.Height - 1, toolbarWrap.Width, toolbarWrap.Height - 1);
        };
        var bar = MakeLayout(6, 0, 100, 0, 0, 0, 0);

        // Segmented tab track (dynamically measured for crisp fit at any DPI)
        byForum.Padding = UiTheme.Pad(12, 0, 12, 0);
        byPost.Padding = UiTheme.Pad(12, 0, 12, 0);
        byForum.FitWidth(86);
        byPost.FitWidth(86);
        int tabW = Math.Max(byForum.Width, byPost.Width);
        int segPad = UiTheme.S(3);
        int segGap = UiTheme.S(2);
        int segH = UiTheme.S(36);
        int tabH = segH - segPad * 2;
        var segTrack = new Panel {
            Height = segH, Width = tabW * 2 + segPad * 2 + segGap,
            Margin = UiTheme.Pad(0, 0, 14, 0), BackColor = Color.Transparent, Anchor = AnchorStyles.Left
        };
        EnableDoubleBuffer(segTrack);
        segTrackRef = segTrack;
        segTrack.Paint += (s, e) => {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            if (!(UiTheme.IsDark && PaintFrostedBackground(e.Graphics, segTrack, true))) {
                e.Graphics.Clear(UiTheme.Surface);
            }
            using (var path = UiTheme.RoundRect(new RectangleF(0.5f, 0.5f, segTrack.Width - 1.5f, segTrack.Height - 1.5f), UiTheme.Sf(9f))) {
                using (var brush = new SolidBrush(UiTheme.SegmentTrack)) e.Graphics.FillPath(brush, path);
                if (UiTheme.IsDark) {
                    using (var pen = new Pen(UiTheme.Border, 1f)) e.Graphics.DrawPath(pen, path);
                }
            }
        };
        byForum.SetBounds(segPad, segPad, tabW, tabH);
        byPost.SetBounds(segPad + tabW + segGap, segPad, tabW, tabH);
        segTrack.Controls.Add(byForum);
        segTrack.Controls.Add(byPost);
        bar.Controls.Add(segTrack, 0, 0);

        // Search input
        var searchWrap = new RoundedInput(search, 36, 9.5f);
        roundedInputs.Add(searchWrap);
        searchWrap.Anchor = AnchorStyles.Left | AnchorStyles.Right;
        searchWrap.Margin = UiTheme.Pad(0, 0, 10, 0);
        search.AccessibleName = "搜索结果";
        bar.Controls.Add(searchWrap, 1, 0);

        // Sort mode dropdown (controls both forum summary and Excel export order)
        var sortWrap = new Panel {
            Width = UiTheme.S(126), Height = UiTheme.S(36),
            Anchor = AnchorStyles.Left, Margin = UiTheme.Pad(0, 0, 10, 0), BackColor = Color.Transparent
        };
        EnableDoubleBuffer(sortWrap);
        sortWrapRef = sortWrap;
        sortWrap.Paint += (s, e) => {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            if (!(UiTheme.IsDark && PaintFrostedBackground(e.Graphics, sortWrap, true))) {
                e.Graphics.Clear(UiTheme.Surface);
            }
            using (var path = UiTheme.RoundRect(new RectangleF(0.5f, 0.5f, sortWrap.Width - 1.5f, sortWrap.Height - 1.5f), UiTheme.Sf(8f))) {
                using (var fill = new SolidBrush(UiTheme.IsDark ? UiTheme.SurfaceAlt : UiTheme.Surface)) e.Graphics.FillPath(fill, path);
                using (var pen = new Pen(UiTheme.BorderStrong, 1f)) e.Graphics.DrawPath(pen, path);
            }
        };
        sortBox.Font = UiTheme.Face(9.2f, false);
        sortBox.BackColor = UiTheme.IsDark ? UiTheme.SurfaceAlt : UiTheme.Surface;
        sortBox.ForeColor = UiTheme.Ink;
        sortBox.AccessibleName = "排序方式";
        sortBox.Items.Add("按吧等级排序");
        sortBox.Items.Add("按发言数排序");
        sortBox.SelectedIndex = 0;
        Action layoutSortCombo = () => {
            int ch = sortBox.Height;
            int y = Math.Max(UiTheme.S(2), (sortWrap.Height - ch) / 2);
            int padX = UiTheme.S(6);
            sortBox.SetBounds(padX, y, Math.Max(UiTheme.S(40), sortWrap.Width - padX * 2), ch);
        };
        sortWrap.Controls.Add(sortBox);
        sortWrap.Resize += (s, e) => layoutSortCombo();
        layoutSortCombo();
        bar.Controls.Add(sortWrap, 2, 0);

        // Forum filter dropdown inside sleek rounded frame (vertically centered at any DPI)
        var comboWrap = new Panel {
            Width = UiTheme.S(152), Height = UiTheme.S(36),
            Anchor = AnchorStyles.Left, Margin = UiTheme.Pad(0, 0, 10, 0), BackColor = Color.Transparent
        };
        EnableDoubleBuffer(comboWrap);
        comboWrapRef = comboWrap;
        comboWrap.Paint += (s, e) => {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            if (!(UiTheme.IsDark && PaintFrostedBackground(e.Graphics, comboWrap, true))) {
                e.Graphics.Clear(UiTheme.Surface);
            }
            using (var path = UiTheme.RoundRect(new RectangleF(0.5f, 0.5f, comboWrap.Width - 1.5f, comboWrap.Height - 1.5f), UiTheme.Sf(8f))) {
                using (var fill = new SolidBrush(UiTheme.IsDark ? UiTheme.SurfaceAlt : UiTheme.Surface)) e.Graphics.FillPath(fill, path);
                using (var pen = new Pen(UiTheme.BorderStrong, 1f)) e.Graphics.DrawPath(pen, path);
            }
        };
        forum.Font = UiTheme.Face(9.2f, false);
        forum.BackColor = UiTheme.IsDark ? UiTheme.SurfaceAlt : UiTheme.Surface;
        forum.ForeColor = UiTheme.Ink;
        forum.AccessibleName = "按贴吧筛选";
        Action layoutCombo = () => {
            int ch = forum.Height;
            int y = Math.Max(UiTheme.S(2), (comboWrap.Height - ch) / 2);
            int padX = UiTheme.S(6);
            forum.SetBounds(padX, y, Math.Max(UiTheme.S(40), comboWrap.Width - padX * 2), ch);
        };
        comboWrap.Controls.Add(forum);
        comboWrap.Resize += (s, e) => layoutCombo();
        layoutCombo();
        bar.Controls.Add(comboWrap, 3, 0);

        onlyMissing.Font = UiTheme.Face(9f, false);
        onlyMissing.ForeColor = UiTheme.InkSoft;
        onlyMissing.BackColor = Color.Transparent;
        onlyMissing.Margin = UiTheme.Pad(2, 0, 12, 0);
        bar.Controls.Add(onlyMissing, 4, 0);

        excel.Anchor = AnchorStyles.Left;
        excel.FitWidth(104);
        bar.Controls.Add(excel, 5, 0);

        toolbarWrap.Controls.Add(bar);
        dataLayout.Controls.Add(toolbarWrap, 0, 0);

        // Table styling
        EnableDoubleBuffer(table);
        table.Dock = DockStyle.Fill;
        table.VirtualMode = true;
        table.ReadOnly = true;
        table.AllowUserToAddRows = false;
        table.AllowUserToDeleteRows = false;
        table.MultiSelect = false;
        table.AllowUserToResizeRows = false;
        table.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        table.AutoGenerateColumns = false;
        table.BackgroundColor = UiTheme.Surface;
        table.BorderStyle = BorderStyle.None;
        table.RowHeadersVisible = false;
        table.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
        table.GridColor = UiTheme.Divider;
        table.EnableHeadersVisualStyles = false;
        table.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
        table.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
        table.ColumnHeadersHeight = UiTheme.S(40);
        table.ColumnHeadersDefaultCellStyle.BackColor = UiTheme.SurfaceAlt;
        table.ColumnHeadersDefaultCellStyle.ForeColor = UiTheme.Muted;
        table.ColumnHeadersDefaultCellStyle.Font = UiTheme.Face(8.8f, true);
        table.ColumnHeadersDefaultCellStyle.Padding = UiTheme.Pad(12, 0, 8, 0);
        table.DefaultCellStyle.Font = UiTheme.Face(9.4f, false);
        table.DefaultCellStyle.ForeColor = UiTheme.Ink;
        table.DefaultCellStyle.BackColor = UiTheme.Surface;
        table.DefaultCellStyle.Padding = UiTheme.Pad(12, 0, 8, 0);
        table.DefaultCellStyle.SelectionBackColor = UiTheme.SurfaceSelect;
        table.DefaultCellStyle.SelectionForeColor = UiTheme.Ink;
        table.AlternatingRowsDefaultCellStyle.BackColor = UiTheme.TableRowAlt;
        table.RowTemplate.Height = UiTheme.S(40);

        resultHost.Padding = UiTheme.Pad(0, 0, 0, 4);
        resultHost.Controls.Add(table);
        empty.Dock = DockStyle.Fill;
        empty.AutoSize = false;
        empty.TextAlign = ContentAlignment.MiddleCenter;
        empty.ForeColor = UiTheme.Muted;
        empty.BackColor = UiTheme.Surface;
        resultHost.Controls.Add(empty);

        dataLayout.Controls.Add(resultHost, 0, 1);
        dataCard.Controls.Add(dataLayout);
        body.Controls.Add(dataCard, 0, 3);

        // === Bottom Footer ===
        var foot = new Panel { Dock = DockStyle.Fill, BackColor = Color.Transparent, Margin = new Padding(0) };
        EnableDoubleBuffer(foot);
        footRef = foot;
        foot.Paint += (s, e) => {
            if (UiTheme.IsDark) {
                PaintFrostedBackground(e.Graphics, foot, true);
                using (var b = new SolidBrush(Color.FromArgb(50, 0, 0, 0))) {
                    e.Graphics.FillRectangle(b, 0, 0, foot.Width, foot.Height);
                }
            } else {
                e.Graphics.Clear(UiTheme.Surface);
            }
        };
        busyRail.Paint += (s, e) => {
            e.Graphics.Clear(UiTheme.Border);
            if (!isBusy) return;
            int barW = Math.Max(UiTheme.S(140), busyRail.Width / 4);
            int x = (pulsePos % (busyRail.Width + barW)) - barW;
            var seg = new RectangleF(x, 0, barW, busyRail.Height);
            using (var grad = new LinearGradientBrush(seg, UiTheme.Brand, UiTheme.BrandCyan, 0f)) {
                e.Graphics.FillRectangle(grad, seg);
            }
        };
        foot.Controls.Add(busyRail);

        var footInner = MakeLayout(3, 0, 100, 0);
        footInner.Padding = UiTheme.Pad(22, 0, 22, 0);

        statusDot.Anchor = AnchorStyles.Left;
        statusDot.Paint += (s, e) => {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            int d = Math.Max(7, UiTheme.S(8));
            int off = (statusDot.Width - d) / 2;
            using (var b = new SolidBrush(dotColor)) e.Graphics.FillEllipse(b, off, off, d, d);
        };
        status.Dock = DockStyle.Fill;
        status.AutoSize = false;
        status.AutoEllipsis = true;
        status.TextAlign = ContentAlignment.MiddleLeft;
        softLabels.Add(status);
        var shortcutHint = LabelFor("双击行查看详情 · Enter 打开 · Esc 返回按吧汇总", 8.5f, false, UiTheme.Faint);
        shortcutHint.Anchor = AnchorStyles.Right;
        faintLabels.Add(shortcutHint);

        footInner.Controls.Add(statusDot, 0, 0);
        footInner.Controls.Add(status, 1, 0);
        footInner.Controls.Add(shortcutHint, 2, 0);
        foot.Controls.Add(footInner);
        root.Controls.Add(foot, 0, 2);

        // === Events ===
        pulseTimer.Tick += (s, e) => { pulsePos += UiTheme.S(14); busyRail.Invalidate(); };
        themeBtn.Click += (s, e) => ShowThemeDialog();
        noticeBtn.Click += (s, e) => ShowNoticeDialog();
        import.Click += (s, e) => OpenLocal();
        start.Click += async (s, e) => await Collect();
        stop.Click += (s, e) => { if (active != null) { active.Cancel(); SetStatus("正在保存已取得的记录…", UiTheme.Amber); } };
        enrich.Click += async (s, e) => await Recheck();
        excel.Click += (s, e) => ExportWorkbook();
        byForum.Click += (s, e) => ReturnToAllForums();
        byPost.Click += (s, e) => {
            if (!detail) SaveForumScroll(-1);
            Switch(true);
        };
        chTiebaId.Click += (s, e) => SetSearchChannel(SearchChannel.TiebaId);
        chHomeLink.Click += (s, e) => SetSearchChannel(SearchChannel.HomeLink);
        chUsername.Click += (s, e) => SetSearchChannel(SearchChannel.Username);
        target.TextChanged += (s, e) => UpdateChannelHint();
        sortBox.SelectedIndexChanged += (s, e) => {
            if (refreshing) return;
            var next = sortBox.SelectedIndex == 1 ? ForumSortMode.ByCount : ForumSortMode.ByLevel;
            if (next != sortMode) ApplySortMode(next);
        };
        search.TextChanged += (s, e) => { if (!refreshing) RefreshTable(); };
        forum.SelectedIndexChanged += (s, e) => {
            if (refreshing) return;
            if (!detail && forum.SelectedIndex == 0 && hasSavedForumPos) {
                ReturnToAllForums();
                return;
            }
            RefreshTable();
        };
        onlyMissing.CheckedChanged += (s, e) => { if (!refreshing) RefreshTable(); };
        table.CellValueNeeded += CellValue;
        table.CellPainting += PaintCell;
        table.ColumnHeaderMouseClick += (s, e) => {
            if (detail) return;
            if (e.ColumnIndex == 1) ApplySortMode(ForumSortMode.ByCount);
            else if (e.ColumnIndex == 4) ApplySortMode(ForumSortMode.ByLevel);
        };
        KeyDown += (s, e) => {
            if (e.KeyCode == Keys.Escape && (detail || forum.SelectedIndex > 0)) {
                if (search.Focused && search.Text.Length > 0) {
                    search.Clear();
                    e.Handled = true;
                    return;
                }
                if (!target.Focused) {
                    e.Handled = true;
                    e.SuppressKeyPress = true;
                    ReturnToAllForums();
                }
            }
        };
        table.CellMouseEnter += (s, e) => {
            if (e.RowIndex != hoverRow) {
                int prev = hoverRow; hoverRow = e.RowIndex;
                if (prev >= 0 && prev < table.RowCount) table.InvalidateRow(prev);
                if (hoverRow >= 0 && hoverRow < table.RowCount) table.InvalidateRow(hoverRow);
            }
        };
        table.MouseLeave += (s, e) => {
            if (hoverRow >= 0 && hoverRow < table.RowCount) {
                int prev = hoverRow; hoverRow = -1; table.InvalidateRow(prev);
            } else hoverRow = -1;
        };
        table.CellDoubleClick += (s, e) => Activate(e.RowIndex);
        table.KeyDown += (s, e) => {
            if (e.KeyCode == Keys.Enter && table.CurrentRow != null) {
                e.Handled = true; e.SuppressKeyPress = true; Activate(table.CurrentRow.Index);
            }
        };
        FormClosing += (s, e) => {
            if (active != null) {
                closeAfterCancel = true; e.Cancel = true; active.Cancel();
                SetStatus("正在保存已取得的记录并关闭…", UiTheme.Amber);
            }
        };
        target.KeyDown += async (s, e) => {
            if (e.KeyCode == Keys.Enter && start.Enabled) { e.SuppressKeyPress = true; await Collect(); }
        };
        HandleCreated += (s, e) => ApplyModernCaption();
        Shown += (s, e) => {
            layoutSortCombo();
            layoutCombo();
            SetSearchChannel(searchChannel);
            Cue(search, "搜索吧名、帖子标题或发言内容");
        };

        UpdateData();
        Busy(false);
        Switch(false);
    }

    void Busy(bool on)
    {
        isBusy = on;
        start.Enabled = import.Enabled = enrich.Enabled = target.Enabled = grades.Enabled = !on;
        chTiebaId.Enabled = chHomeLink.Enabled = chUsername.Enabled = !on;
        stop.Enabled = on;
        excel.Enabled = !on && data.Count > 0;
        if (on) {
            pulsePos = 0;
            pulseTimer.Start();
            dotColor = UiTheme.Brand;
        } else {
            pulseTimer.Stop();
            dotColor = UiTheme.Emerald;
        }
        statusDot.Invalidate();
        busyRail.Invalidate();
    }

    void SetSearchChannel(SearchChannel next)
    {
        searchChannel = next;
        chTiebaId.SetStyleKind(next == SearchChannel.TiebaId ? PillStyle.SegmentActive : PillStyle.SegmentIdle);
        chHomeLink.SetStyleKind(next == SearchChannel.HomeLink ? PillStyle.SegmentActive : PillStyle.SegmentIdle);
        chUsername.SetStyleKind(next == SearchChannel.Username ? PillStyle.SegmentActive : PillStyle.SegmentIdle);
        target.MaxLength = next == SearchChannel.TiebaId ? 50 : (next == SearchChannel.Username ? 60 : 300);
        if (target.Text.Length > target.MaxLength) {
            target.Text = target.Text.Substring(0, target.MaxLength);
        }
        if (target.IsHandleCreated) {
            string cueText = next == SearchChannel.TiebaId
                ? "直接粘贴含数字贴吧 ID 的文本（自动提取数字，限 50 字）"
                : (next == SearchChannel.HomeLink
                    ? "粘贴贴吧个人主页链接或 tb. 开头 portrait（支持带文案）"
                    : "输入百度用户名（精确匹配，支持纯数字用户名）");
            Cue(target, cueText);
        }
        UpdateChannelHint();
    }

    void UpdateChannelHint()
    {
        if (searchChannel == SearchChannel.TiebaId) {
            string digits = Feed.ExtractTiebaIdDigits(target.Text);
            string counter = " (" + target.Text.Length + "/50)";
            if (digits.Length > 0) {
                inputHint.Text = "将自动提取贴吧 ID：" + digits + counter;
                inputHint.ForeColor = UiTheme.Emerald;
            } else {
                inputHint.Text = "粘贴含数字贴吧 ID 的文本自动提取数字" + counter;
                inputHint.ForeColor = UiTheme.Faint;
            }
        } else if (searchChannel == SearchChannel.HomeLink) {
            inputHint.Text = "支持贴吧个人主页链接或 tb. 开头 portrait（可直接粘贴分享文案）";
            inputHint.ForeColor = UiTheme.Faint;
        } else {
            inputHint.Text = "按百度用户名精确查找（支持纯数字用户名）";
            inputHint.ForeColor = UiTheme.Faint;
        }
    }

    void SaveForumScroll(int selectedIndex)
    {
        if (detail || forum.SelectedIndex > 0 || !String.IsNullOrWhiteSpace(search.Text)) return;
        int topRow = -1;
        try {
            if (table.RowCount > 0) topRow = table.FirstDisplayedScrollingRowIndex;
        } catch {}
        savedForumTopRow = topRow;
        savedForumAnchor = (topRow >= 0 && topRow < visibleGroups.Count) ? visibleGroups[topRow].Name : null;
        int selIdx = selectedIndex >= 0 ? selectedIndex : (table.CurrentRow != null ? table.CurrentRow.Index : -1);
        savedForumSelected = (selIdx >= 0 && selIdx < visibleGroups.Count) ? visibleGroups[selIdx].Name : null;
        hasSavedForumPos = true;
    }

    void ApplySortMode(ForumSortMode next)
    {
        sortMode = next;
        int wantIdx = next == ForumSortMode.ByCount ? 1 : 0;
        if (sortBox.SelectedIndex != wantIdx) {
            refreshing = true;
            sortBox.SelectedIndex = wantIdx;
            refreshing = false;
        }
        UpdateData();
        if (!detail) UpdateForumColumnHeaders();
        SetStatus("已切换为" + (sortMode == ForumSortMode.ByCount ? "「按发言数排序」" : "「按吧等级排序」") + "（导出 Excel 同步按此排序）", UiTheme.Brand);
    }

    void UpdateForumColumnHeaders()
    {
        if (detail || table.Columns.Count < 6) return;
        table.Columns[1].HeaderText = sortMode == ForumSortMode.ByCount ? "回复数 ▼" : "回复数";
        table.Columns[4].HeaderText = sortMode == ForumSortMode.ByLevel ? "观测到的等级 ▼" : "观测到的等级";
    }

    void ReturnToAllForums()
    {
        bool needsRestore = detail || forum.SelectedIndex > 0 || !String.IsNullOrWhiteSpace(search.Text);
        if (!needsRestore) return;
        ResetFilters();
        Switch(false);
        if (hasSavedForumPos && table.RowCount > 0) {
            int anchorIdx = savedForumAnchor != null ? visibleGroups.FindIndex(g => g.Name == savedForumAnchor) : -1;
            int selIdx = savedForumSelected != null ? visibleGroups.FindIndex(g => g.Name == savedForumSelected) : -1;
            int topIdx = anchorIdx >= 0 ? anchorIdx : savedForumTopRow;
            if (topIdx < 0 || topIdx >= table.RowCount) topIdx = selIdx >= 0 ? selIdx : 0;
            try {
                if (selIdx >= 0 && selIdx < table.RowCount && table.Columns.Count > 0) {
                    table.ClearSelection();
                    table.CurrentCell = table.Rows[selIdx].Cells[0];
                    table.Rows[selIdx].Selected = true;
                }
                if (topIdx >= 0 && topIdx < table.RowCount) {
                    table.FirstDisplayedScrollingRowIndex = topIdx;
                }
            } catch {}
        }
    }

    void Switch(bool posts)
    {
        detail = posts;
        byPost.SetStyleKind(detail ? PillStyle.SegmentActive : PillStyle.SegmentIdle);
        byForum.SetStyleKind(!detail ? PillStyle.SegmentActive : PillStyle.SegmentIdle);
        onlyMissing.Visible = detail;
        hoverRow = -1;
        table.RowCount = 0;
        table.Columns.Clear();
        var titles = detail
            ? new[] { "贴吧", "发言时间", "等级", "发言内容", "核验说明" }
            : new[] {
                "贴吧",
                sortMode == ForumSortMode.ByCount ? "回复数 ▼" : "回复数",
                "有等级", "缺等级",
                sortMode == ForumSortMode.ByLevel ? "观测到的等级 ▼" : "观测到的等级",
                "最近发言"
            };
        var weights = detail ? new[] { 16, 17, 9, 38, 20 } : new[] { 26, 11, 11, 11, 18, 23 };
        for (int i = 0; i < titles.Length; i++) {
            var col = new DataGridViewTextBoxColumn {
                HeaderText = titles[i], AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill,
                FillWeight = weights[i], SortMode = DataGridViewColumnSortMode.NotSortable
            };
            if (!detail && (i == 1 || i == 2 || i == 3)) {
                col.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
                col.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleRight;
            }
            if (detail && i == 2) {
                col.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
                col.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleCenter;
            }
            table.Columns.Add(col);
        }
        RefreshTable();
        if (detail && table.RowCount > 0) {
            try { table.FirstDisplayedScrollingRowIndex = 0; } catch {}
        }
    }

    void PaintCell(object sender, DataGridViewCellPaintingEventArgs e)
    {
        if (e.RowIndex < 0 || e.ColumnIndex < 0) return;

        bool selected = (e.State & DataGridViewElementStates.Selected) != 0;
        bool hovered = !selected && e.RowIndex == hoverRow;
        Color bg = selected ? UiTheme.SurfaceSelect
            : (hovered ? UiTheme.SurfaceHover : (e.RowIndex % 2 == 1 ? UiTheme.TableRowAlt : UiTheme.Surface));

        using (var bgBrush = new SolidBrush(bg)) e.Graphics.FillRectangle(bgBrush, e.CellBounds);
        using (var linePen = new Pen(UiTheme.Divider, 1f))
            e.Graphics.DrawLine(linePen, e.CellBounds.Left, e.CellBounds.Bottom - 1, e.CellBounds.Right, e.CellBounds.Bottom - 1);

        string text = Convert.ToString(e.Value, CultureInfo.InvariantCulture) ?? "";

        if (detail && e.ColumnIndex == 2) {
            bool hasLevel = text.Length > 0 && text != "—";
            string pillText = hasLevel ? "Lv." + text : "缺失";
            Color pFg = hasLevel ? UiTheme.Emerald : UiTheme.Amber;
            Color pFill = hasLevel ? UiTheme.EmeraldTint : UiTheme.AmberTint;
            Color pBorder = hasLevel ? UiTheme.EmeraldBorder : UiTheme.AmberBorder;

            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var f = UiTheme.Face(8.3f, true);
            var sz = TextRenderer.MeasureText(pillText, f, new Size(UiTheme.S(120), UiTheme.S(32)), TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
            int pw = Math.Min(e.CellBounds.Width - UiTheme.S(10), sz.Width + UiTheme.S(14));
            int ph = Math.Min(e.CellBounds.Height - UiTheme.S(8), Math.Max(UiTheme.S(22), sz.Height + UiTheme.S(4)));
            var pr = new RectangleF(
                e.CellBounds.X + (e.CellBounds.Width - pw) / 2f,
                e.CellBounds.Y + (e.CellBounds.Height - ph) / 2f,
                pw, ph);
            using (var path = UiTheme.RoundRect(pr, ph / 2f)) {
                using (var fb = new SolidBrush(pFill)) e.Graphics.FillPath(fb, path);
                using (var pen = new Pen(pBorder, 1f)) e.Graphics.DrawPath(pen, path);
            }
            TextRenderer.DrawText(e.Graphics, pillText, f, Rectangle.Round(pr), pFg,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
            e.Handled = true;
            return;
        }

        Font cellFont = table.DefaultCellStyle.Font;
        Color fg = UiTheme.Ink;
        TextFormatFlags flags = TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix;

        if (!detail) {
            if (e.ColumnIndex == 0) { cellFont = UiTheme.Face(9.4f, true); }
            else if (e.ColumnIndex == 1) { flags |= TextFormatFlags.Right; cellFont = UiTheme.Face(9.4f, true); }
            else if (e.ColumnIndex == 2) { flags |= TextFormatFlags.Right; fg = UiTheme.Emerald; cellFont = UiTheme.Face(9.4f, true); }
            else if (e.ColumnIndex == 3) {
                flags |= TextFormatFlags.Right;
                fg = text != "0" ? UiTheme.Amber : UiTheme.Faint;
                cellFont = UiTheme.Face(9.4f, text != "0");
            } else if (e.ColumnIndex == 4) {
                fg = text == "—" ? UiTheme.Faint : UiTheme.BrandText;
                cellFont = UiTheme.Face(9.2f, text != "—");
            } else if (e.ColumnIndex == 5) { fg = UiTheme.Muted; }
        } else {
            if (e.ColumnIndex == 0) { cellFont = UiTheme.Face(9.2f, true); }
            else if (e.ColumnIndex == 1) { fg = UiTheme.Muted; }
            else if (e.ColumnIndex == 4) { fg = UiTheme.Muted; cellFont = UiTheme.Face(8.6f, false); }
        }

        int padL = UiTheme.S(12), padR = UiTheme.S(8);
        var textRect = new Rectangle(e.CellBounds.X + padL, e.CellBounds.Y, Math.Max(4, e.CellBounds.Width - padL - padR), e.CellBounds.Height);
        TextRenderer.DrawText(e.Graphics, text, cellFont, textRect, fg, flags);
        e.Handled = true;
    }

    void UpdateData()
    {
        groups = Reports.Groups(data, sortMode);
        int graded = groups.Sum(g => g.Graded);
        int missCount = data.Count - graded;
        total.Text = data.Count.ToString("N0");
        forums.Text = groups.Count(g => g.Name != "").ToString("N0");
        found.Text = graded.ToString("N0");
        missing.Text = missCount.ToString("N0");
        missing.ForeColor = missCount > 0 ? UiTheme.Amber : UiTheme.Faint;
        rateBadge.Text = data.Count > 0 ? String.Format(CultureInfo.InvariantCulture, "{0:0.0}%", graded * 100.0 / data.Count) : "";

        string selection = forum.SelectedIndex > 0 ? forum.SelectedItem.ToString() : null;
        refreshing = true;
        forum.BeginUpdate();
        forum.Items.Clear();
        forum.Items.Add("全部贴吧");
        foreach (var g in groups.Where(g => g.Name != "")) forum.Items.Add(g.Name);
        if (groups.Any(g => g.Name == "")) forum.Items.Add(MissingForumLabel);
        forum.SelectedIndex = selection != null && forum.Items.IndexOf(selection) > 0 ? forum.Items.IndexOf(selection) : 0;
        forum.EndUpdate();
        refreshing = false;
        excel.Enabled = active == null && data.Count > 0;
        RefreshTable();
    }

    bool ContainsText(string v, string term) { return v.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0; }

    void RefreshTable()
    {
        string term = search.Text.Trim(), selected = forum.SelectedIndex > 0 ? forum.SelectedItem.ToString() : null;
        if (selected == MissingForumLabel) selected = "";
        var set = groups.Where(g => selected == null || g.Name == selected);
        if (detail) {
            filtered = set.SelectMany(g => g.Replies).Where(r => (!onlyMissing.Checked || !Reports.HasGrade(r)) &&
                (ContainsText(r[4], term) || ContainsText(r[6], term) || ContainsText(r[5], term))).ToList();
        } else {
            visibleGroups = set.Where(g => ContainsText(g.Name, term) || g.Replies.Any(r => ContainsText(r[6], term))).ToList();
        }
        int count = detail ? filtered.Count : visibleGroups.Count;
        hoverRow = -1;
        if (table.Columns.Count > 0) { table.RowCount = count; table.Invalidate(); }
        empty.Visible = count == 0;
        if (count == 0) {
            empty.Text = data.Count == 0
                ? "在上方输入贴吧个人主页链接、贴吧 ID 或用户名开始采集，或点击右上角「打开 CSV」"
                : "没有匹配的记录，试试清空搜索词或切换贴吧筛选";
            empty.BringToFront();
        }
        forum.Enabled = data.Count > 0;
    }

    void CellValue(object sender, DataGridViewCellValueEventArgs e)
    {
        if (e.RowIndex < 0 || e.ColumnIndex < 0) return;
        if (detail && e.RowIndex < filtered.Count) {
            var r = filtered[e.RowIndex];
            e.Value = new[] { r[4] == "" ? MissingForumLabel : r[4], r[2], Reports.HasGrade(r) ? r[8] : "—", r[6], r[9] }[e.ColumnIndex];
        }
        if (!detail && e.RowIndex < visibleGroups.Count) {
            var g = visibleGroups[e.RowIndex];
            e.Value = new[] {
                g.Name == "" ? MissingForumLabel : g.Name,
                g.Replies.Count.ToString(), g.Graded.ToString(), (g.Replies.Count - g.Graded).ToString(),
                g.Levels == "" ? "—" : g.Levels, g.Latest
            }[e.ColumnIndex];
        }
    }

    void Activate(int index)
    {
        if (index < 0) return;
        if (!detail) {
            if (index >= visibleGroups.Count) return;
            SaveForumScroll(index);
            string name = visibleGroups[index].Name;
            string targetItem = name == "" ? MissingForumLabel : name;
            refreshing = true;
            try {
                search.Clear();
                onlyMissing.Checked = false;
                if (forum.Items.IndexOf(targetItem) >= 0) forum.SelectedItem = targetItem;
            } finally { refreshing = false; }
            Switch(true);
            return;
        }
        if (index >= filtered.Count) return;
        var r = filtered[index];
        using (var dlg = new Form {
            Text = "发言详情", Font = Font, Icon = Icon, AutoScaleMode = AutoScaleMode.None,
            Size = new Size(UiTheme.S(700), UiTheme.S(470)),
            MinimumSize = new Size(UiTheme.S(500), UiTheme.S(360)),
            StartPosition = FormStartPosition.CenterParent, BackColor = UiTheme.Canvas, ForeColor = UiTheme.Ink
        }) {
            dlg.HandleCreated += (s, e) => UiTheme.ApplyCaptionToForm(dlg);
            var outer = new Panel { Dock = DockStyle.Fill, Padding = UiTheme.Pad(18), BackColor = UiTheme.Canvas };
            var wrap = new CardPanel { Dock = DockStyle.Fill, Padding = UiTheme.Pad(22, 18, 22, 18) };
            var layout = MakeLayout(1, 100);
            RowAuto(layout);
            RowAuto(layout);
            RowAuto(layout);
            RowHeight(layout, 0);
            RowHeight(layout, 50);

            var headRow = Flow();
            headRow.Margin = UiTheme.Pad(0, 0, 0, 4);
            var forumLbl = LabelFor(r[4] == "" ? MissingForumLabel : r[4], 13.5f, true, UiTheme.Ink);
            forumLbl.Margin = UiTheme.Pad(0, 0, 10, 0);
            bool hasLv = Reports.HasGrade(r);
            var lvBadge = new BadgeLabel(
                hasLv ? "Lv." + r[8] : "等级缺失",
                hasLv ? UiTheme.Emerald : UiTheme.Amber,
                hasLv ? UiTheme.EmeraldTint : UiTheme.AmberTint,
                hasLv ? UiTheme.EmeraldBorder : UiTheme.AmberBorder);
            lvBadge.Anchor = AnchorStyles.Left;
            headRow.Controls.Add(forumLbl);
            headRow.Controls.Add(lvBadge);
            layout.Controls.Add(headRow, 0, 0);

            var metaLbl = LabelFor(r[2] + "   ·   " + r[1] + "   ·   " + r[3], 9f, false, UiTheme.Muted);
            metaLbl.Margin = UiTheme.Pad(0, 0, 0, 4);
            layout.Controls.Add(metaLbl, 0, 1);

            string titleText = String.IsNullOrWhiteSpace(r[5]) ? "" : "原帖标题：" + r[5];
            var threadLbl = LabelFor(titleText, 8.8f, false, UiTheme.InkSoft);
            threadLbl.AutoEllipsis = true;
            threadLbl.AutoSize = false;
            threadLbl.Height = UiTheme.S(22);
            threadLbl.Dock = DockStyle.Top;
            layout.Controls.Add(threadLbl, 0, 2);

            var boxHost = new Panel { Dock = DockStyle.Fill, Padding = UiTheme.Pad(12), BackColor = UiTheme.SurfaceAlt, Margin = UiTheme.Pad(0, 8, 0, 10) };
            boxHost.Paint += (s, e) => {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using (var p = UiTheme.RoundRect(new RectangleF(0.5f, 0.5f, boxHost.Width - 1.5f, boxHost.Height - 1.5f), UiTheme.Sf(8f)))
                using (var pen = new Pen(UiTheme.Border, 1f)) e.Graphics.DrawPath(pen, p);
            };
            var contentBox = new TextBox {
                Text = r[6], ReadOnly = true, Multiline = true, BorderStyle = BorderStyle.None,
                Dock = DockStyle.Fill, ScrollBars = ScrollBars.Vertical,
                BackColor = UiTheme.SurfaceAlt, ForeColor = UiTheme.Ink, Font = UiTheme.Face(10f, false)
            };
            boxHost.Controls.Add(contentBox);
            layout.Controls.Add(boxHost, 0, 3);

            var actions = Flow();
            actions.Anchor = AnchorStyles.Right;
            string threadUrl = Reports.ThreadUrl(r[7]);
            var copyBtn = new PillButton("复制正文", PillStyle.Secondary, 34);
            copyBtn.Margin = UiTheme.Pad(0, 8, 8, 0);
            copyBtn.FitWidth(90);
            copyBtn.Click += (s, e) => {
                try { Clipboard.SetText(r[6]); copyBtn.Text = "已复制"; } catch {}
            };
            var copyLinkBtn = new PillButton("复制链接", PillStyle.Secondary, 34);
            copyLinkBtn.Margin = UiTheme.Pad(0, 8, 8, 0);
            copyLinkBtn.FitWidth(90);
            copyLinkBtn.Enabled = threadUrl != null;
            copyLinkBtn.Click += (s, e) => {
                try { Clipboard.SetText(threadUrl ?? r[7]); copyLinkBtn.Text = "已复制"; } catch {}
            };
            var threadBtn = new PillButton("打开主帖", PillStyle.Secondary, 34);
            threadBtn.Margin = UiTheme.Pad(0, 8, 8, 0);
            threadBtn.FitWidth(90);
            threadBtn.Enabled = threadUrl != null;
            threadBtn.Click += (s, e) => {
                try { Process.Start(new ProcessStartInfo(threadUrl) { UseShellExecute = true }); }
                catch (Exception ex) { MessageBox.Show(dlg, ex.Message); }
            };
            var linkBtn = new PillButton("定位原楼层", PillStyle.Primary, 34);
            linkBtn.Margin = UiTheme.Pad(0, 8, 0, 0);
            linkBtn.FitWidth(104);
            linkBtn.Enabled = threadUrl != null;
            linkBtn.Click += (s, e) => {
                try { Process.Start(new ProcessStartInfo(r[7]) { UseShellExecute = true }); }
                catch (Exception ex) { MessageBox.Show(dlg, ex.Message); }
            };
            actions.Controls.Add(copyBtn);
            actions.Controls.Add(copyLinkBtn);
            actions.Controls.Add(threadBtn);
            actions.Controls.Add(linkBtn);
            layout.Controls.Add(actions, 0, 4);

            wrap.Controls.Add(layout);
            outer.Controls.Add(wrap);
            dlg.Controls.Add(outer);
            dlg.ShowDialog(this);
        }
    }

    void OpenRepoUrl()
    {
        try { Process.Start(new ProcessStartInfo(RepoUrl) { UseShellExecute = true }); }
        catch (Exception ex) { SetStatus("无法打开浏览器：" + ex.Message, UiTheme.Rose); }
    }

    void ShowNoticeDialog()
    {
        using (var dlg = new Form {
            Text = "免费开源与合规使用公告", Font = Font, Icon = Icon, AutoScaleMode = AutoScaleMode.None,
            Size = new Size(UiTheme.S(620), UiTheme.S(460)),
            MinimumSize = new Size(UiTheme.S(520), UiTheme.S(400)),
            StartPosition = FormStartPosition.CenterParent, BackColor = UiTheme.Canvas, ForeColor = UiTheme.Ink
        }) {
            dlg.HandleCreated += (s, e) => UiTheme.ApplyCaptionToForm(dlg);
            var outer = new Panel { Dock = DockStyle.Fill, Padding = UiTheme.Pad(18), BackColor = UiTheme.Canvas };
            var wrap = new CardPanel { Dock = DockStyle.Fill, Padding = UiTheme.Pad(22, 18, 22, 18) };
            var layout = MakeLayout(1, 100);
            RowAuto(layout);
            RowHeight(layout, 0);
            RowHeight(layout, 50);

            var head = Flow();
            head.Margin = UiTheme.Pad(0, 0, 0, 10);
            var hTitle = LabelFor("免费开源与合规使用公告", 13.5f, true, UiTheme.Ink);
            hTitle.Margin = UiTheme.Pad(0, 0, 10, 0);
            var hBadge = new BadgeLabel("完全免费 · 谨防受骗", UiTheme.BrandText, UiTheme.BrandTint, UiTheme.BrandBorder);
            hBadge.Anchor = AnchorStyles.Left;
            head.Controls.Add(hTitle);
            head.Controls.Add(hBadge);
            layout.Controls.Add(head, 0, 0);

            string noticeBody =
                "1. 完全免费开源 · 谨防倒卖受骗\r\n" +
                "本软件「贴吧回复工作台（氖猫优化版）」为完全免费开源工具，绝不以任何形式收费。如果您是在闲鱼、淘宝、社交平台或群聊中花钱购买获得的，请立即申请退款并举报倒卖者！\r\n\r\n" +
                "唯一官方 GitHub 开源地址：\r\n" + RepoUrl + "\r\n\r\n" +
                "2. 严禁违法行为与“开盒”\r\n" +
                "本软件不支持且严禁用于任何违法违规行为，包括但不限于：人肉搜索、“开盒”、侵犯公民个人信息、网络暴力、挂人诽谤、恶意骚扰、批量数据倒卖或任何商业用途。\r\n\r\n" +
                "3. 技术边界与责任声明\r\n" +
                "本工具仅用于技术学习与个人公开数据整理，不登录账号，不提供绕过隐私设置、破解验证或突破平台访问限制的功能。请严格遵守相关法律法规及百度贴吧服务条款；一切因违规使用或传播导出数据产生的法律责任与后果均由使用者自行承担，与项目作者无关。";

            var boxHost = new Panel { Dock = DockStyle.Fill, Padding = UiTheme.Pad(12), BackColor = UiTheme.SurfaceAlt, Margin = UiTheme.Pad(0, 2, 0, 10) };
            boxHost.Paint += (s, e) => {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using (var p = UiTheme.RoundRect(new RectangleF(0.5f, 0.5f, boxHost.Width - 1.5f, boxHost.Height - 1.5f), UiTheme.Sf(8f)))
                using (var pen = new Pen(UiTheme.Border, 1f)) e.Graphics.DrawPath(pen, p);
            };
            var textBox = new TextBox {
                Text = noticeBody, ReadOnly = true, Multiline = true, BorderStyle = BorderStyle.None,
                Dock = DockStyle.Fill, ScrollBars = ScrollBars.Vertical,
                BackColor = UiTheme.SurfaceAlt, ForeColor = UiTheme.InkSoft, Font = UiTheme.Face(9.5f, false)
            };
            boxHost.Controls.Add(textBox);
            layout.Controls.Add(boxHost, 0, 1);

            var actions = Flow();
            actions.Anchor = AnchorStyles.Right;
            var copyRepo = new PillButton("复制 GitHub 链接", PillStyle.Secondary, 34);
            copyRepo.Margin = UiTheme.Pad(0, 8, 8, 0);
            copyRepo.FitWidth(128);
            copyRepo.Click += (s, e) => { try { Clipboard.SetText(RepoUrl); copyRepo.Text = "已复制链接"; } catch {} };
            var goRepo = new PillButton("访问 GitHub", PillStyle.Secondary, 34);
            goRepo.Margin = UiTheme.Pad(0, 8, 8, 0);
            goRepo.FitWidth(104);
            goRepo.Click += (s, e) => OpenRepoUrl();
            var okBtn = new PillButton("同意并继续", PillStyle.Primary, 34);
            okBtn.Margin = UiTheme.Pad(0, 8, 0, 0);
            okBtn.FitWidth(104);
            okBtn.Click += (s, e) => dlg.Close();
            actions.Controls.Add(copyRepo);
            actions.Controls.Add(goRepo);
            actions.Controls.Add(okBtn);
            layout.Controls.Add(actions, 0, 2);

            wrap.Controls.Add(layout);
            outer.Controls.Add(wrap);
            dlg.Controls.Add(outer);
            dlg.ShowDialog(this);
        }
    }

    public void LoadLocal(string path)
    {
        var loaded = Reports.Read(path);
        data.Clear();
        data.AddRange(loaded);
        fileLabel = Path.GetFileNameWithoutExtension(path);
        hasSavedForumPos = false;
        ResetFilters();
        UpdateData();
        Switch(false);
        SetStatus("已打开 " + Path.GetFileName(path) + "   ·   双击贴吧行即可查看该吧发言明细", UiTheme.Emerald);
    }

    void ResetFilters()
    {
        refreshing = true;
        search.Clear();
        onlyMissing.Checked = false;
        if (forum.Items.Count > 0) forum.SelectedIndex = 0;
        refreshing = false;
    }

    void OpenLocal()
    {
        using (var dlg = new OpenFileDialog { Filter = "贴吧回复或统计 (*.csv)|*.csv", Title = "打开已有结果" }) {
            if (dlg.ShowDialog(this) != DialogResult.OK) return;
            try { LoadLocal(dlg.FileName); } catch (Exception ex) { SetStatus(ex.Message, UiTheme.Rose); }
        }
    }

    void ExportWorkbook()
    {
        string sortSuffix = sortMode == ForumSortMode.ByCount ? "按发言数" : "按吧等级";
        using (var dlg = new SaveFileDialog { Filter = "Excel 工作簿 (*.xlsx)|*.xlsx", FileName = (fileLabel == "" ? "贴吧回复统计" : fileLabel) + "_工作簿_" + sortSuffix + ".xlsx" }) {
            if (dlg.ShowDialog(this) != DialogResult.OK) return;
            try {
                WorkbookReport.Save(dlg.FileName, data, sortMode);
                SetStatus("已导出 " + data.Count + " 条回复（" + sortSuffix + "排序）至 " + dlg.FileName, UiTheme.Emerald);
            } catch (Exception ex) {
                SetStatus("导出失败。" + ex.Message, UiTheme.Rose);
            }
        }
    }

    async Task Collect()
    {
        if (active != null) return;
        try {
            var input = Feed.Target(target.Text, searchChannel);
            using (var save = new SaveFileDialog { Filter = "回复明细 (*.csv)|*.csv", FileName = "贴吧公开回复_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".csv", OverwritePrompt = false }) {
                if (save.ShowDialog(this) != DialogResult.OK) return;
                string path = save.FileName;
                string grouped = Path.Combine(Path.GetDirectoryName(path), Path.GetFileNameWithoutExtension(path) + "_发言涉及的吧.csv");
                if (File.Exists(path) || File.Exists(grouped)) throw new IOException("同名文件已存在，请选择新文件名。");
                active = new CancellationTokenSource();
                Busy(true);
                SetStatus("正在识别账号…", UiTheme.Brand);
                string id = await Feed.Resolve(input, active.Token);
                int current = 1;
                using (var file = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.Read))
                using (var writer = new StreamWriter(file, new UTF8Encoding(true))) {
                    var summary = new ForumSummary(grouped, grades.Checked);
                    var saveWatch = Stopwatch.StartNew();
                    var uiWatch = Stopwatch.StartNew();
                    int pagesSinceSave = 0;
                    bool uiDirty = false;
                    Task pendingSave = Task.FromResult(0);
                    data.Clear();
                    fileLabel = Path.GetFileNameWithoutExtension(path);
                    hasSavedForumPos = false;
                    ResetFilters();
                    UpdateData();
                    Switch(false);
                    Exception caught = null;
                    try {
                        int count = await Feed.Export(id, writer, Feed.Page,
                            (p, n) => { current = p; SetStatus("正在读取第 " + p + " 页，已保存 " + n + " 条回复。", UiTheme.Brand); },
                            active.Token, 600,
                            p => MessageBox.Show(this, "连续 20 页为空，服务仍提示还有后续数据。继续读取吗？", "第 " + p + " 页", MessageBoxButtons.YesNo) == DialogResult.Yes,
                            grades.Checked,
                            rows => {
                                foreach (var r in rows) { if (!grades.Checked) { r[8] = ""; r[9] = ""; r[10] = ""; } data.Add(r); }
                                summary.Add(rows, false);
                                pagesSinceSave++;
                                if (data.Count <= 500 || uiWatch.ElapsedMilliseconds >= 400) { UpdateData(); uiWatch.Restart(); uiDirty = false; } else uiDirty = true;
                                if ((pagesSinceSave >= 10 || saveWatch.ElapsedMilliseconds >= 5000) && pendingSave.IsCompleted) {
                                    pagesSinceSave = 0; saveWatch.Restart();
                                    pendingSave = Task.Run(() => summary.Save());
                                }
                            },
                            grades.Checked ? new PublicGrades((n, f) => SetStatus("第 " + current + " 页 · 已核验 " + n + " 条，补到等级 " + f + " 条。", UiTheme.Brand), 3) : null);
                        SetStatus("采集完成，共保存 " + count + " 条回复。可点击「导出 Excel」生成工作簿。", UiTheme.Emerald);
                    } catch (Exception ex) { caught = ex; }
                    try { await pendingSave; } catch {}
                    await Task.Run(() => summary.Save());
                    if (uiDirty) UpdateData();
                    if (caught != null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(caught).Throw();
                }
            }
        } catch (OperationCanceledException) {
            SetStatus(active != null && active.IsCancellationRequested
                ? "采集已停止，已保存的数据可继续查看和导出。"
                : "请求超时，已保存的数据可继续查看和导出。", UiTheme.Amber);
        } catch (Exception ex) {
            SetStatus("采集未完成。" + ex.Message, UiTheme.Rose);
        } finally {
            EndTask();
        }
    }

    async Task Recheck()
    {
        if (active != null) return;
        try {
            using (var src = new OpenFileDialog { Filter = "回复明细 (*.csv)|*.csv", Title = "选择原始回复明细 CSV" })
            using (var dst = new SaveFileDialog { Filter = "统计表 (*.csv)|*.csv", OverwritePrompt = false }) {
                if (src.ShowDialog(this) != DialogResult.OK) return;
                var source = src.FileName;
                const string suffix = "_发言涉及的吧.csv";
                if (source.EndsWith(suffix)) {
                    string sibling = source.Substring(0, source.Length - suffix.Length) + ".csv";
                    if (File.Exists(sibling)) source = sibling;
                }
                dst.InitialDirectory = Path.GetDirectoryName(source);
                dst.FileName = Path.GetFileNameWithoutExtension(source) + "_按吧统计_" + DateTime.Now.ToString("HHmmss") + ".csv";
                if (dst.ShowDialog(this) != DialogResult.OK) return;
                if (File.Exists(dst.FileName)) throw new IOException("同名文件已存在，请选择新文件名。");
                active = new CancellationTokenSource();
                Busy(true);
                SetStatus("正在读取已有明细…", UiTheme.Brand);
                var checker = new PublicGrades((n, f) => SetStatus("已核验 " + n + " 条原帖，补到等级 " + f + " 条。", UiTheme.Brand), 3);
                int count = await ForumSummary.Rebuild(source, dst.FileName, checker, active.Token);
                LoadLocal(dst.FileName);
                SetStatus((active.IsCancellationRequested ? "已停止核验，" : "已完成，") + "已整理 " + count + " 条回复。统计表已保存。",
                    active.IsCancellationRequested ? UiTheme.Amber : UiTheme.Emerald);
            }
        } catch (Exception ex) {
            SetStatus("整理未完成。" + ex.Message, UiTheme.Rose);
        } finally {
            EndTask();
        }
    }

    void EndTask()
    {
        if (active != null) active.Dispose();
        active = null;
        Busy(false);
        if (closeAfterCancel) { closeAfterCancel = false; if (!IsDisposed) BeginInvoke((Action)Close); }
    }

    [STAThread]
    public static void Main(string[] args)
    {
        System.Net.ServicePointManager.SecurityProtocol |= System.Net.SecurityProtocolType.Tls12;
        System.Net.ServicePointManager.DefaultConnectionLimit = 16;
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        var window = new DeskWindow();
        if (args.Length == 1 && File.Exists(args[0])) {
            try { window.LoadLocal(args[0]); } catch (Exception ex) { window.SetStatus(ex.Message, UiTheme.Rose); }
        }
        Application.Run(window);
    }
}
