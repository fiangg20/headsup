using System.Diagnostics;

namespace HeadsUp;

internal sealed class Detector
{
    private const int HitsNeeded = 3;
    private const long CooldownMs = 6000;
    private const long SelfQuietMs = 2500;
    private const long CalibrateMs = 4000;

    private readonly Settings settings;
    private readonly Stopwatch clock = Stopwatch.StartNew();
    private readonly List<double> calibrationLevels = new();
    private double floor = -60;
    private bool floorReady;
    private int hits;
    private int gap;
    private double hitMin;
    private double hitMax;
    private long quietUntil;
    private long cooldownUntil;
    private long calibrateUntil;

    public event Action? Called;

    public event Action<bool>? CalibrationDone;

    public bool Calibrating { get; private set; }

    public bool SelfTalking => clock.ElapsedMilliseconds < quietUntil;

    public double Threshold
    {
        get
        {
            if (settings.ManualAlert)
            {
                return settings.AlertDb;
            }

            double margin = 20 - settings.Sensitivity * 1.5;
            return Math.Max(floor + margin, -52);
        }
    }

    public Detector(Settings settings)
    {
        this.settings = settings;
    }

    public void BeginCalibration()
    {
        calibrationLevels.Clear();
        Calibrating = true;
        calibrateUntil = clock.ElapsedMilliseconds + CalibrateMs;
    }

    public void CancelCalibration()
    {
        Calibrating = false;
        calibrationLevels.Clear();
    }

    public void Process(double db)
    {
        long now = clock.ElapsedMilliseconds;

        if (Calibrating)
        {
            calibrationLevels.Add(db);
            if (now >= calibrateUntil)
            {
                FinishCalibration(now);
            }

            return;
        }

        if (!floorReady)
        {
            floor = Math.Max(db, -80);
            floorReady = true;
        }

        double threshold = Threshold;

        if (db < floor)
        {
            floor = floor * 0.6 + db * 0.4;
        }
        else if (db < threshold)
        {
            floor += (db - floor) * 0.02;
        }
        else
        {
            floor += (db - floor) * 0.0005;
        }

        if (db > settings.CeilingDb)
        {
            hits = 0;
            gap = 0;
            quietUntil = now + SelfQuietMs;
            return;
        }

        if (now < quietUntil)
        {
            hits = 0;
            return;
        }

        if (db >= threshold)
        {
            if (hits == 0)
            {
                hitMin = db;
                hitMax = db;
            }

            hits++;
            gap = 0;
            hitMin = Math.Min(hitMin, db);
            hitMax = Math.Max(hitMax, db);

            if (hits >= HitsNeeded && hitMax - hitMin >= 3 && now >= cooldownUntil)
            {
                hits = 0;
                cooldownUntil = now + CooldownMs;
                Called?.Invoke();
            }
            else if (hits > 30)
            {
                hits = 0;
            }
        }
        else
        {
            gap++;
            if (gap >= 2)
            {
                hits = 0;
            }
        }
    }

    private void FinishCalibration(long now)
    {
        Calibrating = false;
        bool ok = false;

        if (calibrationLevels.Count > 5)
        {
            var sorted = calibrationLevels.OrderBy(v => v).ToList();
            double loud = sorted[(int)(sorted.Count * 0.85)];
            if (loud > floor + 12)
            {
                settings.CeilingDb = Math.Clamp(loud - 6, -60.0, -3.0);
                settings.Save();
                ok = true;
            }
        }

        calibrationLevels.Clear();
        quietUntil = now + SelfQuietMs;
        CalibrationDone?.Invoke(ok);
    }
}
