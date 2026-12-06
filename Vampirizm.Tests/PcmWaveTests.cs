using System.Text;
using Vampirizm.Audio;

internal static class PcmWaveTests
{
    internal static readonly (string Name, Action Run)[] Cases =
    {
        ("WAV reader decodes signed PCM and skips padded metadata", () =>
        {
            using var stream = Wave();
            float[] samples = PcmWave.Read(stream, out int channels, out int rate);
            Check(channels == 2 && rate == 44100 && samples.Length == 4);
            Check(samples[0] == -1f && samples[1] == 0 && samples[2] == 32767 / 32768f && samples[3] == 0.5f);
        }),
        ("WAV reader rejects unsupported encoding and incomplete audio frames", () =>
        {
            using var encoding = Wave(format: 3);
            Reject(encoding);
            using var partialFrame = Wave(dataSize: 6);
            Reject(partialFrame);
            using var empty = Wave(dataSize: 0);
            Reject(empty);
        }),
        ("WAV reader rejects truncated chunk data", () =>
        {
            using var original = Wave();
            byte[] bytes = original.ToArray();
            Array.Resize(ref bytes, bytes.Length - 2);
            // Keep the RIFF size valid while the data chunk itself claims more than exists.
            BitConverter.GetBytes(bytes.Length - 8).CopyTo(bytes, 4);
            using var truncated = new MemoryStream(bytes);
            Reject(truncated);
        }),
        ("Both embedded serpent WAVs decode with their original rates and durations", () =>
        {
            foreach (var asset in new[] { (Name: "SERPENT_SCREAM", Rate: 44100, Frames: 97920),
                                         (Name: "SERPENT_DEATH", Rate: 48000, Frames: 115129) })
            {
                using Stream stream = typeof(PcmWaveTests).Assembly.GetManifestResourceStream("Vampirizm.Assets.sound." + asset.Name + ".wav")
                    ?? throw new Exception("Missing embedded WAV: " + asset.Name);
                float[] samples = PcmWave.Read(stream, out int channels, out int rate);
                Check(channels == 2 && rate == asset.Rate && samples.Length == asset.Frames * channels);
                Check(samples.All(value => float.IsFinite(value) && value >= -1 && value <= 1));
                Check(samples.Any(value => Math.Abs(value) > 0.01f));
            }
        })
    };

    private static MemoryStream Wave(ushort format = 1, int dataSize = 8)
    {
        var stream = new MemoryStream();
        using (var writer = new BinaryWriter(stream, Encoding.ASCII, true))
        {
            writer.Write(Encoding.ASCII.GetBytes("RIFF"));
            writer.Write(0);
            writer.Write(Encoding.ASCII.GetBytes("WAVEJUNK"));
            writer.Write(3);
            writer.Write(new byte[] { 1, 2, 3, 0 }); // odd-sized chunk plus padding
            writer.Write(Encoding.ASCII.GetBytes("fmt "));
            writer.Write(18);
            writer.Write(format);
            writer.Write((ushort)2);
            writer.Write(44100);
            writer.Write(44100 * 4);
            writer.Write((ushort)4);
            writer.Write((ushort)16);
            writer.Write((ushort)0); // format extension
            writer.Write(Encoding.ASCII.GetBytes("data"));
            writer.Write(dataSize);
            byte[] pcm = { 0, 128, 0, 0, 255, 127, 0, 64 };
            writer.Write(pcm, 0, dataSize);
            stream.Position = 4;
            writer.Write((int)stream.Length - 8);
        }
        stream.Position = 0;
        return stream;
    }

    private static void Reject(Stream stream)
    {
        try { PcmWave.Read(stream, out _, out _); }
        catch (InvalidDataException) { return; }
        throw new Exception("Expected invalid WAV to be rejected.");
    }

    private static void Check(bool condition)
    {
        if (!condition) throw new Exception("WAV assertion failed.");
    }
}
