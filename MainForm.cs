using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace HeadsUp;

internal sealed class MainForm : Form
{
    private const int HotkeyId = 1;
    private const int WmHotkey = 0x0312;
    private const uint ModAlt = 0x0001;
    private const uint ModControl = 0x0002;
    private const uint ModNoRepeat = 0x4000;
    private const uint KeyP = 0x50;

    private static readonly Color Back = Color.FromArgb(16, 17, 22);
    private static readonly Color Surface = Color.FromArgb(27, 29, 37);
    private static readonly Color Ink = Color.FromArgb(236, 238, 244);
    private static readonly Color Dim = Color.FromArgb(138, 143, 160);
    private static readonly Color Amber = Color.FromArgb(255, 176, 64);
    private static readonly Color Mint = Color.FromArgb(84, 214, 164);
    private static readonly Color Rose = Color.FromArgb(255, 107, 122);

    [DllImport("user32.dll")]
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint modifiers, uint vk);

    [DllImport("user32.dll")]
    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    [DllImport("psapi.dll")]
    private static extern bool EmptyWorkingSet(IntPtr process);

    private readonly Settings settings;
    private readonly MicMonitor monitor = new();
    private readonly Detector detector;
    private readonly NotifyIcon tray;
    private readonly ToolStripMenuItem pauseItem;
    private readonly LevelMeter meter = new();
    private readonly FlatSlider slider = new();
    private readonly Label dot = new();
    private readonly Label statusLabel = new();
    private readonly Label hintLabel = new();
    private readonly Label sensitivityValue = new();
    private readonly Label calibrateHint = new();
    private readonly Button calibrateButton;
    private readonly Button pauseButton;
    private readonly System.Windows.Forms.Timer trimTimer = new() { Interval = 1500 };
    private Banner? banner;
    private bool hideOnStart;
    private bool paused;
    private bool exiting;
    private long alertUntil;
    private IntPtr hotkeyWindow;

    public MainForm(bool startHidden)
    {
        hideOnStart = startHidden;
        settings = Settings.Load();
        detector = new Detector(settings);

        SuspendLayout();
        Text = "HeadsUp";
        AutoScaleDimensions = new SizeF(96F, 96F);
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(400, 584);
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Back;
        ForeColor = Ink;
        Font = new Font("Segoe UI", 9.5F);
        Icon = System.Drawing.Icon.ExtractAssociatedIcon(Environment.ProcessPath!) ?? Icon;

        AddLabel(this, "HeadsUp", 24, 14, 352, 36, new Font("Segoe UI Semibold", 20F), Ink);
        AddLabel(this, "Listens through your mic and alerts you when someone nearby is calling you.", 24, 52, 352, 36, Font, Dim);

        var card = new Panel { Bounds = new Rectangle(24, 94, 352, 64), BackColor = Surface };
        Controls.Add(card);

        dot.Text = "\u25CF";
        dot.Font = new Font("Segoe UI", 18F);
        dot.Bounds = new Rectangle(12, 10, 34, 44);
        dot.ForeColor = Mint;
        dot.BackColor = Color.Transparent;
        card.Controls.Add(dot);

        statusLabel.Bounds = new Rectangle(50, 10, 292, 26);
        statusLabel.Font = new Font("Segoe UI Semibold", 13F);
        statusLabel.ForeColor = Ink;
        statusLabel.BackColor = Color.Transparent;
        card.Controls.Add(statusLabel);

        hintLabel.Bounds = new Rectangle(50, 36, 292, 22);
        hintLabel.Font = new Font("Segoe UI", 9F);
        hintLabel.ForeColor = Dim;
        hintLabel.BackColor = Color.Transparent;
        card.Controls.Add(hintLabel);

        meter.Bounds = new Rectangle(24, 170, 352, 82);
        Controls.Add(meter);

        AddLabel(this, "Sensitivity", 24, 264, 200, 22, new Font("Segoe UI Semibold", 10.5F), Ink);

        sensitivityValue.Bounds = new Rectangle(276, 264, 100, 22);
        sensitivityValue.Font = new Font("Segoe UI", 10F);
        sensitivityValue.ForeColor = Dim;
        sensitivityValue.TextAlign = ContentAlignment.TopRight;
        sensitivityValue.BackColor = Color.Transparent;
        Controls.Add(sensitivityValue);

        slider.Bounds = new Rectangle(24, 288, 352, 30);
        slider.BackColor = Back;
        slider.Minimum = 1;
        slider.Maximum = 10;
        slider.Value = settings.Sensitivity;
        UpdateSensitivityLabel();
        Controls.Add(slider);

        calibrateButton = MakeButton("Calibrate my voice", new Rectangle(24, 326, 352, 40), Surface, Ink);
        Controls.Add(calibrateButton);

        calibrateHint.Bounds = new Rectangle(24, 370, 352, 34);
        calibrateHint.Font = new Font("Segoe UI", 9F);
        calibrateHint.ForeColor = Dim;
        calibrateHint.BackColor = Color.Transparent;
        calibrateHint.Text = "Tap it, then talk normally for 4 seconds so HeadsUp learns to ignore your own voice.";
        Controls.Add(calibrateHint);

        var chimeCheck = AddCheck("Play a chime in my headset", 414, settings.Chime);
        var bannerCheck = AddCheck("Show a banner on screen", 440, settings.Banner);
        var toastCheck = AddCheck("Show a Windows notification", 466, settings.Toast);
        var startupCheck = AddCheck("Start with Windows (runs in the tray)", 492, settings.StartWithWindows);

        pauseButton = MakeButton("Pause listening", new Rectangle(24, 528, 352, 40), Amber, Color.FromArgb(24, 20, 12));
        Controls.Add(pauseButton);

        AddLabel(this, "Ctrl + Alt + P pauses or resumes from anywhere", 24, 570, 352, 16, new Font("Segoe UI", 8.5F), Dim);

        slider.ValueChanged += (_, _) =>
        {
            settings.Sensitivity = slider.Value;
            settings.ManualAlert = false;
            settings.Save();
            UpdateSensitivityLabel();
            RefreshMeterMarkers();
        };

        meter.ThresholdChanged += db =>
        {
            settings.ManualAlert = true;
            settings.AlertDb = Math.Round(Math.Min(db, settings.CeilingDb - 3), 1);
            UpdateSensitivityLabel();
            RefreshMeterMarkers();
        };

        meter.CeilingChanged += db =>
        {
            settings.CeilingDb = Math.Round(Math.Max(db, detector.Threshold + 3), 1);
            RefreshMeterMarkers();
        };

        meter.ThresholdReset += () =>
        {
            settings.ManualAlert = false;
            settings.Save();
            UpdateSensitivityLabel();
            RefreshMeterMarkers();
        };

        meter.DragEnded += () => settings.Save();

        chimeCheck.CheckedChanged += (_, _) =>
        {
            settings.Chime = chimeCheck.Checked;
            settings.Save();
        };

        bannerCheck.CheckedChanged += (_, _) =>
        {
            settings.Banner = bannerCheck.Checked;
            settings.Save();
        };

        toastCheck.CheckedChanged += (_, _) =>
        {
            settings.Toast = toastCheck.Checked;
            settings.Save();
        };

        startupCheck.CheckedChanged += (_, _) =>
        {
            settings.StartWithWindows = startupCheck.Checked;
            settings.Save();
            ApplyStartup(startupCheck.Checked);
        };

        calibrateButton.Click += (_, _) => BeginCalibration();
        pauseButton.Click += (_, _) => SetPaused(!paused);

        tray = new NotifyIcon { Icon = Icon, Text = "HeadsUp", Visible = true };
        var menu = new ContextMenuStrip();
        menu.Items.Add("Open HeadsUp", null, (_, _) => ShowWindow());
        pauseItem = new ToolStripMenuItem("Pause listening", null, (_, _) => SetPaused(!paused));
        menu.Items.Add(pauseItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Exit", null, (_, _) => ExitApp());
        tray.ContextMenuStrip = menu;
        tray.DoubleClick += (_, _) => ShowWindow();

        monitor.Level += OnLevel;
        detector.Called += OnCalled;
        detector.CalibrationDone += OnCalibrationDone;
        trimTimer.Tick += (_, _) =>
        {
            trimTimer.Stop();
            Trim();
        };

        ResumeLayout(false);

        StartListening();
        ScheduleTrim();
    }

    protected override void SetVisibleCore(bool value)
    {
        if (hideOnStart)
        {
            hideOnStart = false;
            value = false;
            if (!IsHandleCreated)
            {
                CreateHandle();
            }
        }

        base.SetVisibleCore(value);
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        int on = 1;
        DwmSetWindowAttribute(Handle, 20, ref on, sizeof(int));
        hotkeyWindow = Handle;
        RegisterHotKey(hotkeyWindow, HotkeyId, ModControl | ModAlt | ModNoRepeat, KeyP);
    }

    protected override void OnHandleDestroyed(EventArgs e)
    {
        if (hotkeyWindow != IntPtr.Zero)
        {
            UnregisterHotKey(hotkeyWindow, HotkeyId);
            hotkeyWindow = IntPtr.Zero;
        }

        base.OnHandleDestroyed(e);
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WmHotkey && m.WParam.ToInt32() == HotkeyId)
        {
            SetPaused(!paused);
            return;
        }

        base.WndProc(ref m);
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (!exiting && e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;
            Hide();
            ScheduleTrim();
            return;
        }

        base.OnFormClosing(e);
    }

    private static Label AddLabel(Control parent, string text, int x, int y, int w, int h, Font font, Color color)
    {
        var label = new Label
        {
            Text = text,
            Bounds = new Rectangle(x, y, w, h),
            Font = font,
            ForeColor = color,
            BackColor = Color.Transparent,
            AutoSize = false
        };
        parent.Controls.Add(label);
        return label;
    }

    private CheckBox AddCheck(string text, int y, bool isOn)
    {
        var box = new CheckBox
        {
            Text = text,
            Bounds = new Rectangle(24, y, 352, 24),
            Checked = isOn,
            ForeColor = Ink,
            BackColor = Back,
            Cursor = Cursors.Hand
        };
        Controls.Add(box);
        return box;
    }

    private static Button MakeButton(string text, Rectangle bounds, Color back, Color fore)
    {
        var button = new Button
        {
            Text = text,
            Bounds = bounds,
            FlatStyle = FlatStyle.Flat,
            BackColor = back,
            ForeColor = fore,
            UseVisualStyleBackColor = false,
            Cursor = Cursors.Hand,
            Font = new Font("Segoe UI Semibold", 10F)
        };
        button.FlatAppearance.BorderSize = 0;
        button.FlatAppearance.MouseOverBackColor = Lift(back, 16);
        button.FlatAppearance.MouseDownBackColor = Lift(back, 28);
        return button;
    }

    private static Color Lift(Color c, int amount)
    {
        return Color.FromArgb(
            Math.Min(255, c.R + amount),
            Math.Min(255, c.G + amount),
            Math.Min(255, c.B + amount));
    }

    private void StartListening()
    {
        monitor.Start();
        UpdateStatus();
    }

    private void SetPaused(bool value)
    {
        paused = value;

        if (paused)
        {
            detector.CancelCalibration();
            ResetCalibrateButton();
            monitor.Stop();
        }
        else
        {
            StartListening();
        }

        pauseButton.Text = paused ? "Resume listening" : "Pause listening";
        pauseItem.Text = paused ? "Resume listening" : "Pause listening";
        tray.Text = paused ? "HeadsUp (paused)" : "HeadsUp";
        meter.Level = -100;
        meter.Invalidate();
        UpdateStatus();
        ScheduleTrim();
    }

    private void BeginCalibration()
    {
        if (!monitor.Running)
        {
            calibrateHint.Text = "Resume listening first.";
            return;
        }

        detector.BeginCalibration();
        calibrateButton.Enabled = false;
        calibrateButton.Text = "Speak now...";
        calibrateHint.Text = "Talk normally for 4 seconds.";
    }

    private void ResetCalibrateButton()
    {
        calibrateButton.Enabled = true;
        calibrateButton.Text = "Calibrate my voice";
    }

    private void OnCalibrationDone(bool ok)
    {
        ResetCalibrateButton();
        calibrateHint.Text = ok
            ? "Done. HeadsUp now ignores your own voice."
            : "I did not hear you clearly. Try again a little louder.";
    }

    private void OnLevel(double db)
    {
        detector.Process(db);

        if (Visible && WindowState != FormWindowState.Minimized)
        {
            meter.Level = db;
            RefreshMeterMarkers();
            UpdateStatus();
        }
    }

    private void OnCalled()
    {
        alertUntil = Environment.TickCount64 + 3500;

        if (settings.Chime)
        {
            Chime.Play();
        }

        if (settings.Banner)
        {
            banner ??= new Banner();
            banner.Flash();
        }

        if (settings.Toast)
        {
            tray.ShowBalloonTip(2500, "HeadsUp", "Someone is calling you", ToolTipIcon.Info);
        }

        UpdateStatus();
    }

    private void UpdateSensitivityLabel()
    {
        sensitivityValue.Text = settings.ManualAlert ? "Manual" : settings.Sensitivity + " / 10";
    }

    private void RefreshMeterMarkers()
    {
        meter.Threshold = detector.Threshold;
        meter.Ceiling = settings.CeilingDb;
        meter.Invalidate();
    }

    private void UpdateStatus()
    {
        Color color;
        string title;
        string hint;

        if (!monitor.Running)
        {
            if (paused)
            {
                color = Dim;
                title = "Paused";
                hint = "Not listening. The microphone is released.";
            }
            else
            {
                color = Rose;
                title = "Microphone unavailable";
                hint = "Allow desktop apps to use the microphone in Windows privacy settings.";
            }
        }
        else if (detector.Calibrating)
        {
            color = Amber;
            title = "Learning your voice";
            hint = "Keep talking normally.";
        }
        else if (Environment.TickCount64 < alertUntil)
        {
            color = Amber;
            title = "Someone is calling you";
            hint = "A voice was heard near you.";
        }
        else if (detector.SelfTalking)
        {
            color = Mint;
            title = "That is you talking";
            hint = "Ignoring your own voice.";
        }
        else
        {
            color = Mint;
            title = "Listening";
            hint = "Watching for voices around you.";
        }

        dot.ForeColor = color;
        statusLabel.Text = title;
        hintLabel.Text = hint;
    }

    private void ShowWindow()
    {
        Show();
        WindowState = FormWindowState.Normal;
        Activate();
        UpdateStatus();
    }

    private void ExitApp()
    {
        exiting = true;
        monitor.Dispose();
        tray.Visible = false;
        tray.Dispose();
        banner?.Dispose();
        Application.Exit();
    }

    private void ScheduleTrim()
    {
        trimTimer.Stop();
        trimTimer.Start();
    }

    private static void Trim()
    {
        try
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
            using var process = Process.GetCurrentProcess();
            EmptyWorkingSet(process.Handle);
        }
        catch
        {
        }
    }

    private static void ApplyStartup(bool enable)
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", true);
            if (key == null)
            {
                return;
            }

            if (enable)
            {
                key.SetValue("HeadsUp", "\"" + Environment.ProcessPath + "\" --tray");
            }
            else
            {
                key.DeleteValue("HeadsUp", false);
            }
        }
        catch
        {
        }
    }
}
