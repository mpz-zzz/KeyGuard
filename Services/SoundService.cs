using System.IO;
using System.Media;

namespace KeyGuard.Services;

public static class SoundService
{
    private static readonly byte[] LockWav = BuildChimeWav(
        [(523.25, 0.08), (392.00, 0.14)], volume: 0.22);

    private static readonly byte[] UnlockWav = BuildChimeWav(
        [(392.00, 0.08), (587.33, 0.16)], volume: 0.22);

    private static readonly byte[] TickWav = BuildChimeWav(
        [(660.00, 0.045)], volume: 0.10);

    public static void PlayLock() => PlayAsync(LockWav);
    public static void PlayUnlock() => PlayAsync(UnlockWav);
    public static void PlayTick() => PlayAsync(TickWav);

    private static void PlayAsync(byte[] wav)
    {
        Task.Run(() =>
        {
            try
            {
                using var ms = new MemoryStream(wav, writable: false);
                using var player = new SoundPlayer(ms);
                player.PlaySync();
            }
            catch { }
        });
    }

    private static byte[] BuildChimeWav((double Freq, double DurationSec)[] notes, double volume)
    {
        const int sampleRate = 44100;
        var samples = new List<short>();

        foreach (var (freq, dur) in notes)
        {
            int count = (int)(sampleRate * dur);
            for (int i = 0; i < count; i++)
            {
                double t = (double)i / sampleRate;
                // Smooth attack & exponential release envelope for soft modern chime
                double attack = Math.Min(1.0, i / (sampleRate * 0.008));
                double decay = Math.Exp(-4.5 * i / count);
                double env = attack * decay;
                double wave = Math.Sin(2.0 * Math.PI * freq * t)
                            + 0.15 * Math.Sin(4.0 * Math.PI * freq * t);
                double value = Math.Clamp(wave * volume * env, -1.0, 1.0);
                samples.Add((short)(value * short.MaxValue));
            }
        }

        using var ms = new MemoryStream();
        using var bw = new BinaryWriter(ms);
        int byteCount = samples.Count * 2;
        bw.Write("RIFF"u8);
        bw.Write(36 + byteCount);
        bw.Write("WAVE"u8);
        bw.Write("fmt "u8);
        bw.Write(16);
        bw.Write((short)1); // PCM
        bw.Write((short)1); // Mono
        bw.Write(sampleRate);
        bw.Write(sampleRate * 2);
        bw.Write((short)2);
        bw.Write((short)16);
        bw.Write("data"u8);
        bw.Write(byteCount);
        foreach (var s in samples)
        {
            bw.Write(s);
        }
        return ms.ToArray();
    }
}
