using System.Drawing.Drawing2D;

namespace VoidLauncherSetup;

static class Theme
{
    public static readonly Color Bg = Color.FromArgb(11, 14, 26);
    public static readonly Color Side = Color.FromArgb(16, 20, 42);
    public static readonly Color Card = Color.FromArgb(21, 26, 46);
    public static readonly Color Stroke = Color.FromArgb(38, 45, 74);
    public static readonly Color Accent = Color.FromArgb(124, 92, 255);
    public static readonly Color AccentHover = Color.FromArgb(146, 120, 255);
    public static readonly Color Lilac = Color.FromArgb(185, 168, 255);
    public static readonly Color Muted = Color.FromArgb(184, 188, 208);
    public static readonly Color Dim = Color.FromArgb(110, 116, 150);
    public static readonly Color Ok = Color.FromArgb(61, 220, 132);
    public static readonly Color Bad = Color.FromArgb(255, 107, 107);

    /// <summary>Display scale (1.0 at 96 dpi) so fixed pixel sizes stay proportional on high-DPI screens.</summary>
    public static readonly float Scale = ComputeScale();
    static float ComputeScale() { using var g = Graphics.FromHwnd(IntPtr.Zero); return g.DpiX / 96f; }
    public static int S(int v) => (int)Math.Round(v * Scale);

    public static Font F(float pt, FontStyle style = FontStyle.Regular) => new("Segoe UI", pt, style, GraphicsUnit.Point);

    public static GraphicsPath Round(Rectangle r, int radius)
    {
        var p = new GraphicsPath();
        int d = Math.Max(2, radius * 2);
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }
}

interface IStackItem { int HeightFor(int width); }

static class StackExt
{
    public static T Add<T>(this VStack s, T c) where T : Control { s.Controls.Add(c); return c; }
}

/// <summary>Vertical layout that stacks children full-width with even gaps. Children may report their own wrapped height.</summary>
class VStack : Panel, IStackItem
{
    public int Gap { get; set; } = Theme.S(12);
    public Padding Inner { get; set; }

    public VStack()
    {
        SetStyle(ControlStyles.SupportsTransparentBackColor | ControlStyles.OptimizedDoubleBuffer, true);
        BackColor = Color.Transparent;
    }

    static int ChildHeight(Control c, int w) => c is IStackItem s ? s.HeightFor(w) : c.Height;

    public int HeightFor(int width)
    {
        int w = width - Inner.Horizontal, h = Inner.Vertical;
        bool first = true;
        foreach (Control c in Controls)
        {
            if (!c.Visible) continue;
            h += (first ? 0 : Gap) + ChildHeight(c, w);
            first = false;
        }
        return h;
    }

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        int w = ClientSize.Width - Inner.Horizontal, y = Inner.Top;
        bool first = true;
        foreach (Control c in Controls)
        {
            if (!c.Visible) continue;
            if (!first) y += Gap;
            first = false;
            int h = ChildHeight(c, w);
            c.SetBounds(Inner.Left, y, w, h);
            y += h;
        }
    }

    /// <summary>Re-lays out this stack and every nested stack (call after adding or changing children).</summary>
    public void Reflow()
    {
        PerformLayout();
        foreach (Control c in Controls) if (c is VStack v) v.Reflow();
    }
}

/// <summary>A rounded panel with a border, holding stacked content.</summary>
sealed class Card : VStack
{
    public Card() { Inner = new Padding(Theme.S(18)); Gap = Theme.S(10); }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        base.OnPaintBackground(e);
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var r = new Rectangle(0, 0, Width - 1, Height - 1);
        using var path = Theme.Round(r, Theme.S(14));
        using var fill = new SolidBrush(Theme.Card);
        using var pen = new Pen(Theme.Stroke);
        g.FillPath(fill, path);
        g.DrawPath(pen, path);
    }
}

/// <summary>Wrapped text. Reports its own height for a given width.</summary>
sealed class Para : Control, IStackItem
{
    const TextFormatFlags Flags = TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.Left | TextFormatFlags.Top;

    public Para(string text, float size = 10.5f, Color? color = null, bool bold = false)
    {
        SetStyle(ControlStyles.SupportsTransparentBackColor | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = Color.Transparent;
        Font = Theme.F(size, bold ? FontStyle.Bold : FontStyle.Regular);
        ForeColor = color ?? Theme.Muted;
        Text = text;
    }

    public Para AsLink(Action onClick)
    {
        Cursor = Cursors.Hand;
        ForeColor = Theme.Lilac;
        Click += (_, _) => onClick();
        return this;
    }

    public int HeightFor(int width) =>
        TextRenderer.MeasureText(Text.Length == 0 ? " " : Text, Font, new Size(Math.Max(20, width), 0), Flags).Height + Theme.S(2);

    protected override void OnPaint(PaintEventArgs e) => TextRenderer.DrawText(e.Graphics, Text, Font, ClientRectangle, ForeColor, Flags);
    protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); Invalidate(); }
}

/// <summary>"1  Do this" row with a numbered badge.</summary>
sealed class StepRow : Control, IStackItem
{
    const TextFormatFlags Flags = TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.Left | TextFormatFlags.Top;
    readonly int number;

    public StepRow(int number, string text)
    {
        this.number = number;
        SetStyle(ControlStyles.SupportsTransparentBackColor | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = Color.Transparent;
        Font = Theme.F(10.5f);
        ForeColor = Color.White;
        Text = text;
    }

    int TextLeft => Theme.S(42);
    public int HeightFor(int width) =>
        Math.Max(Theme.S(28), TextRenderer.MeasureText(Text, Font, new Size(Math.Max(20, width - TextLeft), 0), Flags).Height + Theme.S(4));

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        int d = Theme.S(28);
        using (var br = new SolidBrush(Theme.Accent)) g.FillEllipse(br, 0, 0, d, d);
        TextRenderer.DrawText(g, number.ToString(), Theme.F(10f, FontStyle.Bold), new Rectangle(0, 0, d, d), Color.White,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        TextRenderer.DrawText(g, Text, Font, new Rectangle(TextLeft, Theme.S(2), Width - TextLeft, Height), ForeColor, Flags);
    }
}

/// <summary>Rounded button. Primary = filled accent; otherwise outlined; Selected highlights a choice.</summary>
class PillButton : Control
{
    bool hover, down;
    public bool Primary { get; set; } = true;
    public bool Selected { get; set; }

    public PillButton()
    {
        SetStyle(ControlStyles.SupportsTransparentBackColor | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer
                 | ControlStyles.ResizeRedraw | ControlStyles.Selectable | ControlStyles.StandardClick, true);
        BackColor = Color.Transparent;
        Font = Theme.F(10.5f, FontStyle.Bold);
        Height = Theme.S(46);
        Cursor = Cursors.Hand;
        TabStop = true;
    }

    protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hover = false; down = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { down = true; Invalidate(); base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { down = false; Invalidate(); base.OnMouseUp(e); }
    protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode is Keys.Enter or Keys.Space) { OnClick(EventArgs.Empty); e.Handled = true; }
        base.OnKeyDown(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var r = new Rectangle(1, 1, Width - 3, Height - 3);
        bool filled = Primary || Selected;
        Color fill = filled ? (hover || down ? Theme.AccentHover : Theme.Accent) : (hover ? Theme.Stroke : Theme.Card);
        Color border = filled ? fill : Theme.Stroke;
        if (!Enabled) { fill = Color.FromArgb(filled ? 70 : 255, filled ? Theme.Accent : Theme.Card); border = Theme.Stroke; }
        using var path = Theme.Round(r, Theme.S(12));
        using (var br = new SolidBrush(fill)) g.FillPath(br, path);
        using (var pen = new Pen(Focused ? Theme.Lilac : border, Focused ? 2f : 1f)) g.DrawPath(pen, path);
        TextRenderer.DrawText(g, Text, Font, ClientRectangle, Enabled ? Color.White : Theme.Dim,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
    }
}

enum StageState { Pending, Active, Done, Failed }

/// <summary>One line of the install checklist with a drawn status icon.</summary>
sealed class StageRow : Control
{
    StageState state = StageState.Pending;
    public StageState State { get => state; set { state = value; Invalidate(); } }

    public StageRow(string text)
    {
        SetStyle(ControlStyles.SupportsTransparentBackColor | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = Color.Transparent;
        Font = Theme.F(10.5f);
        Height = Theme.S(30);
        Text = text;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        int d = Theme.S(20), y = (Height - d) / 2;
        switch (state)
        {
            case StageState.Pending:
                using (var pen = new Pen(Theme.Dim, 2f)) g.DrawEllipse(pen, 1, y + 1, d - 2, d - 2);
                break;
            case StageState.Active:
                using (var br = new SolidBrush(Theme.Accent)) g.FillEllipse(br, 0, y, d, d);
                break;
            case StageState.Done:
                using (var br = new SolidBrush(Theme.Ok)) g.FillEllipse(br, 0, y, d, d);
                using (var pen = new Pen(Color.FromArgb(11, 14, 26), 2.2f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    g.DrawLines(pen, new[] { new PointF(d * 0.27f, y + d * 0.53f), new PointF(d * 0.44f, y + d * 0.70f), new PointF(d * 0.74f, y + d * 0.32f) });
                break;
            case StageState.Failed:
                using (var br = new SolidBrush(Theme.Bad)) g.FillEllipse(br, 0, y, d, d);
                using (var pen = new Pen(Color.White, 2.2f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                {
                    g.DrawLine(pen, d * 0.32f, y + d * 0.32f, d * 0.68f, y + d * 0.68f);
                    g.DrawLine(pen, d * 0.68f, y + d * 0.32f, d * 0.32f, y + d * 0.68f);
                }
                break;
        }
        var color = state == StageState.Pending ? Theme.Muted : Color.White;
        TextRenderer.DrawText(g, Text, Font, new Rectangle(d + Theme.S(12), 0, Width - d - Theme.S(12), Height), color,
            TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix);
    }
}

/// <summary>Thin rounded progress bar.</summary>
sealed class Meter : Control
{
    float value;
    public float Value { get => value; set { this.value = Math.Clamp(value, 0f, 1f); Invalidate(); } }

    public Meter()
    {
        SetStyle(ControlStyles.SupportsTransparentBackColor | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = Color.Transparent;
        Height = Theme.S(8);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var track = new Rectangle(0, 0, Width - 1, Height - 1);
        using (var p = Theme.Round(track, Height / 2)) using (var br = new SolidBrush(Theme.Stroke)) g.FillPath(br, p);
        int w = (int)((Width - 1) * value);
        if (w > Height)
            using (var p = Theme.Round(new Rectangle(0, 0, w, Height - 1), Height / 2)) using (var br = new SolidBrush(Theme.Accent)) g.FillPath(br, p);
    }
}

/// <summary>Left column: logo, name and the four setup steps with their progress.</summary>
sealed class SideBar : Panel
{
    public int Step { get; set; }
    static readonly string[] Labels = { "Welcome", "Prepare your TV", "Find your TV", "Install" };

    public SideBar()
    {
        DoubleBuffered = true;
        BackColor = Theme.Side;
        Dock = DockStyle.Left;
        Width = Theme.S(260);
        ResizeRedraw = true;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        int x = Theme.S(28), y = Theme.S(32), d = Theme.S(46);
        using (var br = new SolidBrush(Theme.Accent)) g.FillEllipse(br, x, y, d, d);
        using (var br = new SolidBrush(Color.Black)) g.FillEllipse(br, x + Theme.S(8), y + Theme.S(8), d - Theme.S(16), d - Theme.S(16));
        using (var pen = new Pen(Theme.Lilac, Theme.S(2)) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            g.DrawArc(pen, x + Theme.S(5), y + Theme.S(5), d - Theme.S(10), d - Theme.S(10), 200, 60);
        TextRenderer.DrawText(g, "Void Launcher", Theme.F(13f, FontStyle.Bold), new Point(x + d + Theme.S(12), y - Theme.S(1)), Color.White);
        TextRenderer.DrawText(g, "Setup", Theme.F(10f), new Point(x + d + Theme.S(12), y + Theme.S(23)), Theme.Lilac);

        for (int i = 0; i < Labels.Length; i++)
        {
            int ry = Theme.S(140) + i * Theme.S(56), cd = Theme.S(30), cx = x;
            bool done = i < Step, now = i == Step;
            using (var br = new SolidBrush(done ? Theme.Ok : now ? Theme.Accent : Theme.Stroke)) g.FillEllipse(br, cx, ry, cd, cd);
            if (done)
                using (var pen = new Pen(Color.FromArgb(11, 14, 26), 2.4f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    g.DrawLines(pen, new[] { new PointF(cx + cd * 0.27f, ry + cd * 0.53f), new PointF(cx + cd * 0.44f, ry + cd * 0.70f), new PointF(cx + cd * 0.74f, ry + cd * 0.32f) });
            else
                TextRenderer.DrawText(g, (i + 1).ToString(), Theme.F(10f, FontStyle.Bold), new Rectangle(cx, ry, cd, cd),
                    now ? Color.White : Theme.Dim, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            TextRenderer.DrawText(g, Labels[i], Theme.F(11f, now ? FontStyle.Bold : FontStyle.Regular),
                new Rectangle(cx + cd + Theme.S(14), ry, Width - cx - cd - Theme.S(30), cd),
                now ? Color.White : done ? Theme.Muted : Theme.Dim, TextFormatFlags.VerticalCenter | TextFormatFlags.Left);
        }
    }
}
