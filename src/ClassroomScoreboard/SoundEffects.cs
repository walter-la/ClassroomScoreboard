using System.Buffers.Binary;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using ClassroomScoreboard.Core;

namespace ClassroomScoreboard;

internal sealed class SoundEffects
{
    private readonly Dictionary<OperationKind, byte[]> clips = [];
    private GCHandle playing;

    [DllImport("winmm.dll", EntryPoint = "PlaySoundW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool PlaySound(IntPtr bytes, IntPtr module, uint flags);

    public void Play(OperationKind kind, int volume)
    {
        if (volume == 0)
        {
            Stop();
            return;
        }
        if (!clips.TryGetValue(kind, out var clip))
        {
            var uri = new Uri($"Assets/{kind}.wav", UriKind.Relative);
            using var resource = Application.GetResourceStream(uri)!.Stream;
            using var buffer = new MemoryStream();
            resource.CopyTo(buffer);
            clips.Add(kind, clip = buffer.ToArray());
        }

        Stop();
        var samples = (byte[])clip.Clone();
        // The bundled PCM WAVs have a fixed 44-byte header and signed 16-bit samples.
        for (var offset = 44; offset + 1 < samples.Length; offset += 2)
        {
            var sample = samples.AsSpan(offset, 2);
            BinaryPrimitives.WriteInt16LittleEndian(sample,
                (short)(BinaryPrimitives.ReadInt16LittleEndian(sample) * volume / 100));
        }

        const uint memoryAsyncNoDefault = 0x0007;
        playing = GCHandle.Alloc(samples, GCHandleType.Pinned);
        if (!PlaySound(playing.AddrOfPinnedObject(), IntPtr.Zero, memoryAsyncNoDefault))
            playing.Free();
    }

    public void Stop()
    {
        if (!playing.IsAllocated)
            return;
        PlaySound(IntPtr.Zero, IntPtr.Zero, 0);
        playing.Free();
    }
}
