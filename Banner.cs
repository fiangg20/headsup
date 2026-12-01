using System.Diagnostics;
using System.Drawing.Drawing2D;

namespace HeadsUp;

internal sealed class Banner : Form
{
    private readonly System.Windows.Forms.Timer timer = new() { Interval = 15 };
    private readonly Stopwatch watch = new();
    private readonly float k;

    public Banner()
    {
        k = Math.Max(1f, DeviceDpi / 96f);
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        TopMost = true;
        BackColor = Color.FromArgb(24, 25, 31);
        DoubleBuffered = true;
        Opacity = 0;
        Size = new Size((int)(380 * k), (int)(72 * k));

        Rectangle area = Screen.PrimaryScreen?.WorkingArea ?? new Rectangle(0, 0, 1280, 720);
        Location = new Point(area.Left + (area.Width - Width) / 2, area.Top + (int)(28 * k));

        using var path = Pill(new Rectangle(0, 0, Width, Height));
        Region = new Region(path);

        timer.Tick += OnTick;
    }

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= 0x08000000 | 0x00000080 | 0x00000020;
            return cp;
        }
    }

    public void Flash()
    {
        watch.Restart();
        Opacity = 0;
        if (!Visible)
        {
            Show();
        }

        timer.Start();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

        float cy = Height / 2f;

        using (var ring = new Pen(Color.FromArgb(110, 255, 176, 64), 2f * k))
        {
            g.DrawEllipse(ring, 22 * k, cy - 14 * k, 28 * k, 28 * k);
        }

        using (var dot = new SolidBrush(Color.FromArgb(255, 176, 64)))
        {
            g.FillEllipse(dot, 29 * k, cy - 7 * k, 14 * k, 14 * k);
        }

        using var titleFont = new Font("Segoe UI Semibold", 13f);
        using var subFont = new Font("Segoe UI", 9.5f);
        using var titleBrush = new SolidBrush(Color.FromArgb(240, 242, 248));
        using var subBrush = new SolidBrush(Color.FromArgb(150, 154, 170));

        g.DrawString("Someone is calling you", titleFont, titleBrush, 66 * k, cy - 21 * k);
        g.DrawString("A voice was heard near you", subFont, subBrush, 67 * k, cy + 4 * k);
    }

    private void OnTick(object? sender, EventArgs e)
    {
        double t = watch.ElapsedMilliseconds;
        double o;

        if (t < 180)
        {
            o = t / 180;
        }
        else if (t < 2780)
        {
            o = 1;
        }
        else if (t < 3230)
        {
            o = 1 - (t - 2780) / 450;
        }
        else
        {
            timer.Stop();
            Hide();
            return;
        }

        Opacity = Math.Clamp(o, 0, 1) * 0.96;
    }

    private static GraphicsPath Pill(Rectangle r)
    {
        int d = r.Height;
        var p = new GraphicsPath();
        p.AddArc(r.X, r.Y, d, d, 90, 180);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 180);
        p.CloseFigure();
        return p;
    }
}
