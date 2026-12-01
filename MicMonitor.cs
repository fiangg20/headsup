using System.Runtime.InteropServices;

namespace HeadsUp;

internal sealed class MicMonitor : IDisposable
{
    private const int BufferCount = 4;
    private const int SampleRate = 16000;
    private const int BufferBytes = SampleRate / 10 * 2;
    private const uint WaveMapper = 0xFFFFFFFF;
    private const uint HeaderDone = 0x1;

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    private struct WaveFormat
    {
        public ushort FormatTag;
        public ushort Channels;
        public uint SamplesPerSec;
        public uint AvgBytesPerSec;
        public ushort BlockAlign;
        public ushort BitsPerSample;
        public ushort Size;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WaveHeader
    {
        public IntPtr Data;
        public uint BufferLength;
        public uint BytesRecorded;
        public IntPtr User;
        public uint Flags;
        public uint Loops;
        public IntPtr Next;
        public IntPtr Reserved;
    }

    [DllImport("winmm.dll")]
    private static extern int waveInOpen(out IntPtr handle, uint deviceId, ref WaveFormat format, IntPtr callback, IntPtr instance, uint flags);

    [DllImport("winmm.dll")]
    private static extern int waveInPrepareHeader(IntPtr handle, IntPtr header, int size);

    [DllImport("winmm.dll")]
    private static extern int waveInUnprepareHeader(IntPtr handle, IntPtr header, int size);

    [DllImport("winmm.dll")]
    private static extern int waveInAddBuffer(IntPtr handle, IntPtr header, int size);

    [DllImport("winmm.dll")]
    private static extern int waveInStart(IntPtr handle);

    [DllImport("winmm.dll")]
    private static extern int waveInReset(IntPtr handle);

    [DllImport("winmm.dll")]
    private static extern int waveInClose(IntPtr handle);

    private readonly IntPtr[] headers = new IntPtr[BufferCount];
    private readonly IntPtr[] buffers = new IntPtr[BufferCount];
    private readonly short[] scratch = new short[BufferBytes / 2];
    private readonly int headerSize = Marshal.SizeOf<WaveHeader>();
    private readonly System.Windows.Forms.Timer timer = new() { Interval = 50 };
    private IntPtr handle;
    private int next;

    public event Action<double>? Level;

    public bool Running { get; private set; }

    public string Error { get; private set; } = "";

    public MicMonitor()
    {
        timer.Tick += (_, _) => Poll();
    }

    public bool Start()
    {
        if (Running)
        {
            return true;
        }

        var format = new WaveFormat
        {
            FormatTag = 1,
            Channels = 1,
            SamplesPerSec = SampleRate,
            AvgBytesPerSec = SampleRate * 2,
            BlockAlign = 2,
            BitsPerSample = 16,
            Size = 0
        };

        int result = waveInOpen(out handle, WaveMapper, ref format, IntPtr.Zero, IntPtr.Zero, 0);
        if (result != 0)
        {
            handle = IntPtr.Zero;
            Error = "Could not open the microphone (code " + result + ")";
            return false;
        }

        for (int i = 0; i < BufferCount; i++)
        {
            buffers[i] = Marshal.AllocHGlobal(BufferBytes);
            headers[i] = Marshal.AllocHGlobal(headerSize);
            Queue(i);
        }

        next = 0;

        if (waveInStart(handle) != 0)
        {
            Running = true;
            Stop();
            Error = "Could not start recording";
            return false;
        }

        Error = "";
        Running = true;
        timer.Start();
        return true;
    }

    public void Stop()
    {
        if (!Running)
        {
            return;
        }

        Running = false;
        timer.Stop();
        waveInReset(handle);

        for (int i = 0; i < BufferCount; i++)
        {
            if (headers[i] != IntPtr.Zero)
            {
                waveInUnprepareHeader(handle, headers[i], headerSize);
                Marshal.FreeHGlobal(headers[i]);
                headers[i] = IntPtr.Zero;
            }

            if (buffers[i] != IntPtr.Zero)
            {
                Marshal.FreeHGlobal(buffers[i]);
                buffers[i] = IntPtr.Zero;
            }
        }

        waveInClose(handle);
        handle = IntPtr.Zero;
    }

    public void Dispose()
    {
        Stop();
        timer.Dispose();
    }

    private void Queue(int index)
    {
        var header = new WaveHeader
        {
            Data = buffers[index],
            BufferLength = BufferBytes
        };

        Marshal.StructureToPtr(header, headers[index], false);
        waveInPrepareHeader(handle, headers[index], headerSize);
        waveInAddBuffer(handle, headers[index], headerSize);
    }

    private void Poll()
    {
        for (int n = 0; n < BufferCount; n++)
        {
            if (!Running)
            {
                return;
            }

            var header = Marshal.PtrToStructure<WaveHeader>(headers[next]);
            if ((header.Flags & HeaderDone) == 0)
            {
                return;
            }

            int bytes = (int)Math.Min(header.BytesRecorded, (uint)BufferBytes);
            double level = Measure(buffers[next], bytes);

            waveInUnprepareHeader(handle, headers[next], headerSize);
            Queue(next);
            next = (next + 1) % BufferCount;

            Level?.Invoke(level);
        }
    }

    private double Measure(IntPtr data, int bytes)
    {
        const int frameSize = 160;
        int count = bytes / 2;
        if (count < frameSize)
        {
            return -100;
        }

        Marshal.Copy(data, scratch, 0, count);

        int frames = count / frameSize;
        var levels = new double[frames];
        double total = 0;
        double peak = -100;

        for (int f = 0; f < frames; f++)
        {
            double sum = 0;
            int start = f * frameSize;
            for (int i = 0; i < frameSize; i++)
            {
                double s = scratch[start + i] / 32768.0;
                sum += s * s;
            }

            total += sum;
            double rms = Math.Sqrt(sum / frameSize);
            levels[f] = rms < 0.00001 ? -100 : 20 * Math.Log10(rms);
            if (levels[f] > peak)
            {
                peak = levels[f];
            }
        }

        int sustained = 0;
        for (int f = 0; f < frames; f++)
        {
            if (levels[f] >= peak - 10)
            {
                sustained++;
            }
        }

        if (sustained >= frames * 0.6)
        {
            double overall = Math.Sqrt(total / (frames * frameSize));
            return overall < 0.00001 ? -100 : 20 * Math.Log10(overall);
        }

        Array.Sort(levels);
        return levels[frames / 2];
    }
}
