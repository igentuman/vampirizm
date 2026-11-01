using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Jotunn.Managers;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Vampirizm.Audio
{
    internal static class SerpentSounds
    {
        private static readonly Dictionary<ZSFX, AudioClip[]> OriginalClips = new Dictionary<ZSFX, AudioClip[]>();
        private static readonly List<AudioClip> LoadedClips = new List<AudioClip>();
        private static EffectList _serpentDeathEffects;
        private static EffectList.EffectData[] _originalDeathEffects;
        private static readonly MethodInfo SetData = typeof(AudioClip).GetMethod("SetData", new[] { typeof(float[]), typeof(int) });

        internal static void Register() => PrefabManager.OnVanillaPrefabsAvailable += Replace;

        private static void Replace()
        {
            PrefabManager.OnVanillaPrefabsAvailable -= Replace;
            AudioClip scream = Load("SERPENT_SCREAM");
            AudioClip death = Load("SERPENT_DEATH");
            ReplaceClips("sfx_serpent_alerted", scream);
            ReplaceClips("sfx_serpent_taunt", scream);
            ReplaceClips("sfx_serpent_death", death);
            if (death != null) EnsureDeathSound();
        }

        private static void EnsureDeathSound()
        {
            GameObject serpent = PrefabManager.Instance.GetPrefab("Serpent");
            Character character = serpent != null ? serpent.GetComponent<Character>() : null;
            GameObject sound = PrefabManager.Instance.GetPrefab("sfx_serpent_death");
            if (character == null || sound == null)
            {
                Plugin.Warn("Could not connect the serpent death sound: serpent or sound prefab is unavailable.");
                return;
            }

            EffectList effects = character.m_deathEffects;
            EffectList.EffectData[] original = effects.m_effectPrefabs;
            foreach (EffectList.EffectData effect in original)
                if (effect.m_prefab == sound && effect.m_enabled) return;

            var withSound = new EffectList.EffectData[original.Length + 1];
            Array.Copy(original, withSound, original.Length);
            withSound[original.Length] = new EffectList.EffectData { m_prefab = sound };
            _serpentDeathEffects = effects;
            _originalDeathEffects = original;
            effects.m_effectPrefabs = withSound;
            Plugin.LogInfo("Connected sfx_serpent_death to the serpent's death effects.");
        }

        private static AudioClip Load(string name)
        {
            AudioClip clip = null;
            try
            {
                using (Stream stream = typeof(SerpentSounds).Assembly.GetManifestResourceStream("Vampirizm.Assets.sound." + name + ".wav"))
                {
                    if (stream == null) throw new FileNotFoundException("Embedded WAV was not found.");
                    float[] samples = PcmWave.Read(stream, out int channels, out int sampleRate);
                    clip = AudioClip.Create(name, samples.Length / channels, channels, sampleRate, false);
                    clip.hideFlags = HideFlags.DontUnloadUnusedAsset;
                    if (!(bool)SetData.Invoke(clip, new object[] { samples, 0 }))
                        throw new InvalidDataException("Unity rejected the audio samples.");
                    LoadedClips.Add(clip);
                    return clip;
                }
            }
            catch (Exception exception)
            {
                if (clip != null) Object.Destroy(clip);
                Plugin.Warn($"Could not load {name}; keeping the original serpent sound: {exception}");
                return null;
            }
        }

        private static void ReplaceClips(string name, AudioClip clip)
        {
            if (clip == null) return;
            GameObject prefab = PrefabManager.Instance.GetPrefab(name);
            ZSFX[] sounds = prefab != null ? prefab.GetComponentsInChildren<ZSFX>(true) : Array.Empty<ZSFX>();
            if (sounds.Length == 0)
            {
                Plugin.Warn($"Serpent sound prefab '{name}' is unavailable; its sound was not replaced.");
                return;
            }
            foreach (ZSFX sound in sounds)
            {
                OriginalClips[sound] = sound.m_audioClips;
                sound.m_audioClips = new[] { clip };
            }
            Plugin.LogInfo($"Replaced {name} with {clip.name}.");
        }

        internal static void Clear()
        {
            PrefabManager.OnVanillaPrefabsAvailable -= Replace;
            if (_serpentDeathEffects != null) _serpentDeathEffects.m_effectPrefabs = _originalDeathEffects;
            _serpentDeathEffects = null;
            _originalDeathEffects = null;
            foreach (var entry in OriginalClips)
                if (entry.Key != null) entry.Key.m_audioClips = entry.Value;
            OriginalClips.Clear();
            foreach (AudioClip clip in LoadedClips)
                if (clip != null) Object.Destroy(clip);
            LoadedClips.Clear();
        }
    }
}
