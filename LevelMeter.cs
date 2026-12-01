using System.Drawing.Drawing2D;

namespace HeadsUp;

internal sealed class LevelMeter : Control
{
    private const double MinDb = -80;
    private static readonly Color Amber = Color.FromArgb(255, 176, 64);
    private static readonly Color Mint = Color.FromArgb(84, 214, 164);
    private static readonly Color Rose = Color.FromArgb(255, 107, 122);
    private static readonly Color Dim = Color.FromArgb(138, 143, 160);
    private static readonly Font SmallFont = new("Segoe UI", 8.5f);

    public double Level { get; set; } = -100;

    public double Threshold { get; set; } = -50;

    public double Ceiling { get; set; } = -22;

    public LevelMeter()
    {
        SetStyle(
            ControlStyles.UserPaint |
            ControlStyles.AllPaintingInPaintEvent |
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

        float k = DeviceDpi / 96f;
        float padX = 16 * k;
        float barTop = 22 * k;
        float barH = 16 * k;
        float w = Width - padX * 2;

        using var dimBrush = new SolidBrush(Dim);
        g.DrawString("MIC LEVEL", SmallFont, dimBrush, padX, 3 * k);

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

        using (var amberPen = new Pen(Amber, 2f * k))
        {
            g.DrawLine(amberPen, tx, barTop - 8 * k, tx, barTop + barH + 8 * k);
        }

        using (var rosePen = new Pen(Rose, 2f * k))
        {
            g.DrawLine(rosePen, cx, barTop - 8 * k, cx, barTop + barH + 8 * k);
        }

        float ly = barTop + barH + 18 * k;
        using var amberBrush = new SolidBrush(Amber);
        using var roseBrush = new SolidBrush(Rose);
        g.FillRectangle(amberBrush, padX, ly + 4 * k, 3 * k, 10 * k);
        g.DrawString("Alert level", SmallFont, dimBrush, padX + 8 * k, ly);
        g.FillRectangle(roseBrush, padX + 130 * k, ly + 4 * k, 3 * k, 10 * k);
        g.DrawString("Your voice limit", SmallFont, dimBrush, padX + 138 * k, ly);
    }

    private static float Pos(double db, float width)
    {
        double f = Math.Clamp((db - MinDb) / 80.0, 0.0, 1.0);
        return (float)(f * width);
    }
}
