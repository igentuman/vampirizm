using System;
using System.IO;
using System.Text;

namespace Vampirizm.Audio
{
    internal static class PcmWave
    {
        internal static float[] Read(Stream stream, out int channels, out int sampleRate)
        {
            channels = sampleRate = 0;
            using (var reader = new BinaryReader(stream, Encoding.ASCII, true))
            {
                if (stream.Length < 12 || ReadId(reader) != "RIFF")
                    throw new InvalidDataException("Expected a RIFF WAV file.");
                long end = 8L + reader.ReadUInt32();
                if (end > stream.Length || ReadId(reader) != "WAVE")
                    throw new InvalidDataException("Invalid WAV header or truncated file.");

                byte[] data = Array.Empty<byte>();
                while (stream.Position + 8 <= end)
                {
                    string id = ReadId(reader);
                    uint size = reader.ReadUInt32();
                    long next = stream.Position + size;
                    if (next > end) throw new InvalidDataException("Truncated WAV chunk.");
                    if (id == "fmt ")
                    {
                        if (size < 16 || reader.ReadUInt16() != 1)
                            throw new InvalidDataException("WAV must use 16-bit PCM encoding.");
                        channels = reader.ReadUInt16();
                        sampleRate = reader.ReadInt32();
                        reader.ReadUInt32(); // byte rate
                        int blockAlign = reader.ReadUInt16();
                        int bits = reader.ReadUInt16();
                        if (channels < 1 || channels > 2 || sampleRate <= 0 || bits != 16 || blockAlign != channels * 2)
                            throw new InvalidDataException("Expected mono or stereo 16-bit PCM WAV.");
                    }
                    else if (id == "data")
                    {
                        data = reader.ReadBytes(checked((int)size));
                    }
                    stream.Position = next + (size & 1); // RIFF chunks are word-aligned.
                }
                if (channels == 0 || data.Length == 0 || data.Length % (channels * 2) != 0)
                    throw new InvalidDataException("WAV is missing its format or complete audio frames.");

                var samples = new float[data.Length / 2];
                for (int i = 0; i < samples.Length; ++i)
                    samples[i] = (short)(data[i * 2] | data[i * 2 + 1] << 8) / 32768f;
                return samples;
            }
        }

        private static string ReadId(BinaryReader reader) => Encoding.ASCII.GetString(reader.ReadBytes(4));
    }
}
