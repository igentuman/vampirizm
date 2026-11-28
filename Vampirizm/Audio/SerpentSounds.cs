using System;
using System.Collections.Generic;
using Jotunn.Managers;
using UnityEngine;

namespace Vampirizm.Audio
{
    internal static class SerpentSounds
    {
        private static readonly Dictionary<ZSFX, AudioClip[]> OriginalClips = new Dictionary<ZSFX, AudioClip[]>();
        private static EffectList _serpentDeathEffects;
        private static EffectList.EffectData[] _originalDeathEffects;

        internal static void Register() => PrefabManager.OnVanillaPrefabsAvailable += Replace;

        private static void Replace()
        {
            PrefabManager.OnVanillaPrefabsAvailable -= Replace;
            AudioClip scream = EmbeddedSounds.GetClip("SERPENT_SCREAM");
            AudioClip death = EmbeddedSounds.GetClip("SERPENT_DEATH");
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
        }
    }
}
