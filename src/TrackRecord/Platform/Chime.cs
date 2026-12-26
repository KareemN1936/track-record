using System.Buffers.Binary;
using System.Text;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Media.Audio;

namespace TrackRecord.Platform;

/// <summary>Two soft notes, made here instead of shipped as a file. They play beside the music, which goes on.</summary>
internal static unsafe class Chime
{
    private const int Rate = 22_050;
    private const int Header = 44;

    /// <summary>Windows reads the sound while it plays, so it must not move in memory.</summary>
    private static byte[]? s_sound;

    public static void Play()
    {
        s_sound ??= Create();
        fixed (byte* sound = s_sound)
        {
            PInvoke.PlaySound((PCWSTR)(char*)sound, default, SND_FLAGS.SND_MEMORY | SND_FLAGS.SND_ASYNC | SND_FLAGS.SND_NODEFAULT);
        }
    }

    private static byte[] Create()
    {
        const int samples = (int)(Rate * 1.5);
        var sound = GC.AllocateArray<byte>(Header + (samples * 2), pinned: true);
        Encoding.ASCII.GetBytes("RIFF").CopyTo(sound, 0);
        BinaryPrimitives.WriteInt32LittleEndian(sound.AsSpan(4), sound.Length - 8);
        Encoding.ASCII.GetBytes("WAVEfmt ").CopyTo(sound, 8);
        BinaryPrimitives.WriteInt32LittleEndian(sound.AsSpan(16), 16);
        BinaryPrimitives.WriteInt16LittleEndian(sound.AsSpan(20), 1);
        BinaryPrimitives.WriteInt16LittleEndian(sound.AsSpan(22), 1);
        BinaryPrimitives.WriteInt32LittleEndian(sound.AsSpan(24), Rate);
        BinaryPrimitives.WriteInt32LittleEndian(sound.AsSpan(28), Rate * 2);
        BinaryPrimitives.WriteInt16LittleEndian(sound.AsSpan(32), 2);
        BinaryPrimitives.WriteInt16LittleEndian(sound.AsSpan(34), 16);
        Encoding.ASCII.GetBytes("data").CopyTo(sound, 36);
        BinaryPrimitives.WriteInt32LittleEndian(sound.AsSpan(40), samples * 2);
        for (var i = 0; i < samples; i++)
        {
            var time = i / (double)Rate;
            var value = Note(time, 587.33) + Note(time - 0.22, 880);
            BinaryPrimitives.WriteInt16LittleEndian(sound.AsSpan(Header + (i * 2)), (short)(value * 5200));
        }

        return sound;
    }

    /// <summary>A struck bar: a quick start, then fading, with a little of the octave above.</summary>
    private static double Note(double time, double pitch) =>
        time < 0
            ? 0
            : Math.Min(1, time / 0.006)
                * Math.Exp(-time * 4.2)
                * (Math.Sin(2 * Math.PI * pitch * time) + (0.18 * Math.Exp(-time * 6) * Math.Sin(4 * Math.PI * pitch * time)));
}
