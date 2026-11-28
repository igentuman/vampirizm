using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Vampirizm.Audio
{
    internal static class EmbeddedSounds
    {
        private static readonly Dictionary<string, AudioClip> Clips = new Dictionary<string, AudioClip>();
        private static readonly MethodInfo SetData = typeof(AudioClip).GetMethod("SetData", new[] { typeof(float[]), typeof(int) });

        internal static AudioClip GetClip(string name)
        {
            if (Clips.TryGetValue(name, out AudioClip clip)) return clip;

            try
            {
                using (Stream stream = typeof(EmbeddedSounds).Assembly.GetManifestResourceStream("Vampirizm.Assets.sound." + name + ".wav"))
                {
                    if (stream == null) throw new FileNotFoundException("Embedded WAV was not found.");
                    float[] samples = PcmWave.Read(stream, out int channels, out int sampleRate);
                    clip = AudioClip.Create(name, samples.Length / channels, channels, sampleRate, false);
                    clip.hideFlags = HideFlags.DontUnloadUnusedAsset;
                    if (!(bool)SetData.Invoke(clip, new object[] { samples, 0 }))
                        throw new InvalidDataException("Unity rejected the audio samples.");
                }
            }
            catch (Exception exception)
            {
                if (clip != null) Object.Destroy(clip);
                clip = null;
                Plugin.Warn($"Could not load {name}: {exception}");
            }

            Clips.Add(name, clip);
            return clip;
        }

        internal static void Clear()
        {
            foreach (AudioClip clip in Clips.Values)
                if (clip != null) Object.Destroy(clip);
            Clips.Clear();
        }
    }
}
