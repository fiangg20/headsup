using System.Drawing.Drawing2D;

namespace HeadsUp;

internal sealed class LevelMeter : Control
{
    private const double MinDb = -80;
    private const double LowestSet = -75;
    private const double HighestSet = -3;
    private static readonly Color Amber = Color.FromArgb(255, 176, 64);
    private static readonly Color Mint = Color.FromArgb(84, 214, 164);
    private static readonly Color Rose = Color.FromArgb(255, 107, 122);
    private static readonly Color Dim = Color.FromArgb(138, 143, 160);
    private static readonly Font SmallFont = new("Segoe UI", 8.5f);
    private int dragging;

    public event Action<double>? ThresholdChanged;

    public event Action<double>? CeilingChanged;

    public event Action? ThresholdReset;

    public event Action? DragEnded;

    public double Level { get; set; } = -100;

    public double Threshold { get; set; } = -50;

    public double Ceiling { get; set; } = -22;

    public LevelMeter()
    {
        SetStyle(
            ControlStyles.UserPaint |
            ControlStyles.AllPaintingInWmPaint |
            ControlStyles.OptimizedDoubleBuffer |
            ControlStyles.ResizeRedraw,
            true);
        BackColor = Color.FromArgb(27, 29, 37);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
        g.Clear(BackColor);

        Geometry(out float padX, out float w, out float k);
        float barTop = 22 * k;
        float barH = 16 * k;

        using var dimBrush = new SolidBrush(Dim);
        g.DrawString("MIC LEVEL  -  drag the lines to adjust", SmallFont, dimBrush, padX, 3 * k);

        using (var track = new SolidBrush(Color.FromArgb(42, 45, 57)))
        {
            g.FillRectangle(track, padX, barTop, w, barH);
        }

        float tx = padX + Pos(Threshold, w);
        float cx = padX + Pos(Ceiling, w);

        if (cx > tx)
        {
            using var zone = new SolidBrush(Color.FromArgb(48, 255, 176, 64));
            g.FillRectangle(zone, tx, barTop - 6 * k, cx - tx, barH + 12 * k);
        }

        float lx = padX + Pos(Level, w);
        Color fillColor = Level > Ceiling ? Rose : (Level >= Threshold ? Amber : Mint);
        if (lx > padX)
        {
            using var fill = new SolidBrush(fillColor);
            g.FillRectangle(fill, padX, barTop, lx - padX, barH);
        }

        using (var amberPen = new Pen(Amber, 3f * k))
        {
            g.DrawLine(amberPen, tx, barTop - 8 * k, tx, barTop + barH + 8 * k);
        }

        using (var rosePen = new Pen(Rose, 3f * k))
        {
            g.DrawLine(rosePen, cx, barTop - 8 * k, cx, barTop + barH + 8 * k);
        }

        float ly = barTop + barH + 18 * k;
        using var amberBrush = new SolidBrush(Amber);
        using var roseBrush = new SolidBrush(Rose);
        g.FillRectangle(amberBrush, padX, ly + 4 * k, 3 * k, 10 * k);
        g.DrawString("Alert level " + Format(Threshold), SmallFont, dimBrush, padX + 8 * k, ly);
        g.FillRectangle(roseBrush, padX + 150 * k, ly + 4 * k, 3 * k, 10 * k);
        g.DrawString("Your voice limit " + Format(Ceiling), SmallFont, dimBrush, padX + 158 * k, ly);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left)
        {
            return;
        }

        dragging = HitMarker(e.X);
        if (dragging != 0)
        {
            Capture = true;
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);

        if (dragging == 0)
        {
            Cursor = HitMarker(e.X) != 0 ? Cursors.SizeWE : Cursors.Default;
            return;
        }

        double db = FromX(e.X);
        if (dragging == 1)
        {
            ThresholdChanged?.Invoke(db);
        }
        else
        {
            CeilingChanged?.Invoke(db);
        }
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (dragging != 0)
        {
            dragging = 0;
            Capture = false;
            DragEnded?.Invoke();
        }
    }

    protected override void OnMouseDoubleClick(MouseEventArgs e)
    {
        base.OnMouseDoubleClick(e);
        if (e.Button == MouseButtons.Left && HitMarker(e.X) == 1)
        {
            ThresholdReset?.Invoke();
        }
    }

    private void Geometry(out float padX, out float w, out float k)
    {
        k = DeviceDpi / 96f;
        padX = 16 * k;
        w = Math.Max(1f, Width - padX * 2);
    }

    private int HitMarker(int x)
    {
        Geometry(out float padX, out float w, out float k);
        float tx = padX + Pos(Threshold, w);
        float cx = padX + Pos(Ceiling, w);
        float reach = 10 * k;
        float dt = Math.Abs(x - tx);
        float dc = Math.Abs(x - cx);

        if (dt > reach && dc > reach)
        {
            return 0;
        }

        return dt <= dc ? 1 : 2;
    }

    private double FromX(int x)
    {
        Geometry(out float padX, out float w, out _);
        double f = Math.Clamp((x - padX) / w, 0.0, 1.0);
        return Math.Clamp(MinDb + f * 80.0, LowestSet, HighestSet);
    }

    private static string Format(double db)
    {
        return Math.Round(db).ToString("0") + " dB";
    }

    private static float Pos(double db, float width)
    {
        double f = Math.Clamp((db - MinDb) / 80.0, 0.0, 1.0);
        return (float)(f * width);
    }
}
