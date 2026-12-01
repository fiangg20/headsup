using System.Drawing.Drawing2D;

namespace HeadsUp;

internal sealed class FlatSlider : Control
{
    private static readonly Color Accent = Color.FromArgb(255, 176, 64);
    private int current = 5;

    public event EventHandler? ValueChanged;

    public int Minimum { get; set; } = 1;

    public int Maximum { get; set; } = 10;

    public int Value
    {
        get => current;
        set
        {
            int clamped = Math.Clamp(value, Minimum, Maximum);
            if (clamped == current)
            {
                return;
            }

            current = clamped;
            Invalidate();
            ValueChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public FlatSlider()
    {
        SetStyle(
            ControlStyles.UserPaint |
            ControlStyles.AllPaintingInPaintEvent |
            ControlStyles.OptimizedDoubleBuffer |
            ControlStyles.ResizeRedraw,
            true);
        TabStop = false;
        Cursor = Cursors.Hand;
        Height = 30;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(BackColor);

        float k = DeviceDpi / 96f;
        float pad = 12 * k;
        float track = 5 * k;
        float cy = Height / 2f;
        float span = Math.Max(1f, Width - pad * 2);
        float frac = Maximum == Minimum ? 0f : (current - Minimum) / (float)(Maximum - Minimum);
        float x = pad + span * frac;

        using (var back = new SolidBrush(Color.FromArgb(52, 55, 68)))
        {
            g.FillRectangle(back, pad, cy - track / 2, span, track);
        }

        using (var fill = new SolidBrush(Accent))
        {
            g.FillRectangle(fill, pad, cy - track / 2, x - pad, track);
        }

        float r = 9 * k;
        using var thumb = new SolidBrush(Color.FromArgb(244, 245, 250));
        g.FillEllipse(thumb, x - r, cy - r, r * 2, r * 2);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        Capture = true;
        Pick(e.X);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (Capture && e.Button == MouseButtons.Left)
        {
            Pick(e.X);
        }
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        Capture = false;
    }

    private void Pick(int x)
    {
        float k = DeviceDpi / 96f;
        float pad = 12 * k;
        float span = Math.Max(1f, Width - pad * 2);
        float frac = Math.Clamp((x - pad) / span, 0f, 1f);
        Value = Minimum + (int)Math.Round(frac * (Maximum - Minimum));
    }
}
