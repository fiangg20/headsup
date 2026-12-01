using System.Media;
using System.Text;

namespace HeadsUp;

internal static class Chime
{
    private static SoundPlayer? player;

    public static void Play()
    {
        try
        {
            player ??= new SoundPlayer(Build());
            player.Play();
        }
        catch
        {
        }
    }

    private static MemoryStream Build()
    {
        const int rate = 22050;
        double[] notes = { 880.0, 1174.7, 1568.0 };
        int per = (int)(rate * 0.14);
        var pcm = new byte[per * notes.Length * 2];

        for (int n = 0; n < notes.Length; n++)
        {
            for (int i = 0; i < per; i++)
            {
                double t = (double)i / rate;
                double attack = Math.Min(1.0, i / (rate * 0.008));
                double decay = Math.Pow(1.0 - (double)i / per, 1.4);
                double sample = Math.Sin(2 * Math.PI * notes[n] * t) * attack * decay * 0.6;
                short value = (short)(sample * short.MaxValue);
                int index = (n * per + i) * 2;
                pcm[index] = (byte)(value & 0xFF);
                pcm[index + 1] = (byte)((value >> 8) & 0xFF);
            }
        }

        var stream = new MemoryStream();
        var writer = new BinaryWriter(stream);
        writer.Write(Encoding.ASCII.GetBytes("RIFF"));
        writer.Write(36 + pcm.Length);
        writer.Write(Encoding.ASCII.GetBytes("WAVE"));
        writer.Write(Encoding.ASCII.GetBytes("fmt "));
        writer.Write(16);
        writer.Write((short)1);
        writer.Write((short)1);
        writer.Write(rate);
        writer.Write(rate * 2);
        writer.Write((short)2);
        writer.Write((short)16);
        writer.Write(Encoding.ASCII.GetBytes("data"));
        writer.Write(pcm.Length);
        writer.Write(pcm);
        writer.Flush();
        stream.Position = 0;
        return stream;
    }
}
