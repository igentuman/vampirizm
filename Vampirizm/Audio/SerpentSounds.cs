using System;
using Jotunn.Managers;
using UnityEngine;
using UnityEngine.Rendering;
using Vampirizm.Creatures;

namespace Vampirizm.Audio
{
    internal static class SerpentSounds
    {
        private static GameObject _alert;
        private static GameObject _taunt;
        private static GameObject _death;
        private static GameObject _tauntTemplate;

        internal static void Register() => PrefabManager.OnVanillaPrefabsAvailable += Create;

        private static void Create()
        {
            PrefabManager.OnVanillaPrefabsAvailable -= Create;
            // Dedicated servers still need to spawn the same network prefabs as clients.
            bool loadClips = !Application.isBatchMode || SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null;
            AudioClip scream = loadClips ? EmbeddedSounds.GetClip("SERPENT_SCREAM") : null;
            AudioClip death = loadClips ? EmbeddedSounds.GetClip("SERPENT_DEATH") : null;
            _alert = CreateSound("VampirizmSerpentKingAlert", "sfx_serpent_alerted", scream);
            _taunt = CreateSound("VampirizmSerpentKingTaunt", "sfx_serpent_taunt", scream);
            _death = CreateSound("VampirizmSerpentKingDeath", "sfx_serpent_death", death);

            var manager = PrefabManager.Instance;
            var vanillaTaunt = manager.GetPrefab("Serpent_taunt");
            if (_taunt == null || vanillaTaunt == null) return;

            // The King's inventory item keeps its vanilla prefab ID and gets its own sound data.
            _tauntTemplate = manager.CreateClonedPrefab("VampirizmSerpentKingTauntTemplate", vanillaTaunt);
            var shared = _tauntTemplate.GetComponent<ItemDrop>().m_itemData.m_shared;
            shared.m_triggerEffect = ReplaceSound(shared.m_triggerEffect, _taunt, false, "sfx_serpent_taunt");
        }

        internal static void Apply(Humanoid serpent, MonsterAI ai)
        {
            ai.m_alertedEffects = ReplaceSound(ai.m_alertedEffects, _alert, false, "sfx_serpent_alerted", "sfx_serpent_idle");
            serpent.m_deathEffects = ReplaceSound(serpent.m_deathEffects, _death, true, "sfx_serpent_death", "sfx_leech_death");
        }

        internal static void ApplyTaunt(Humanoid serpent, ItemDrop.ItemData item)
        {
            if (_tauntTemplate != null && item?.m_dropPrefab != null && item.m_dropPrefab.name == "Serpent_taunt" &&
                SerpentHalloween.IsTransformed(serpent))
                item.m_shared = _tauntTemplate.GetComponent<ItemDrop>().m_itemData.m_shared;
        }

        private static GameObject CreateSound(string name, string source, AudioClip clip)
        {
            var manager = PrefabManager.Instance;
            GameObject original = manager.GetPrefab(source);
            if (original == null || original.GetComponentInChildren<ZSFX>(true) == null)
            {
                Plugin.Warn($"Serpent King sound prefab '{source}' is unavailable.");
                return null;
            }

            GameObject prefab = manager.CreateClonedPrefab(name, original);
            if (clip != null)
            {
                foreach (ZSFX sound in prefab.GetComponentsInChildren<ZSFX>(true))
                    sound.m_audioClips = new[] { clip };
            }
            manager.AddPrefab(prefab);
            return prefab;
        }

        private static EffectList ReplaceSound(EffectList list, GameObject prefab, bool addIfMissing, params string[] sources)
        {
            if (prefab == null) return list;

            var effects = list.m_effectPrefabs;
            int index = Array.FindIndex(effects, effect => effect.m_enabled && effect.m_prefab != null &&
                Array.IndexOf(sources, effect.m_prefab.name) >= 0);
            if (index < 0)
            {
                if (!addIfMissing) return list;
                Array.Resize(ref effects, effects.Length + 1);
                effects[effects.Length - 1] = new EffectList.EffectData { m_prefab = prefab };
            }
            else
            {
                var original = effects[index];
                effects = (EffectList.EffectData[])effects.Clone();
                effects[index] = new EffectList.EffectData
                {
                    m_prefab = prefab,
                    m_enabled = original.m_enabled,
                    m_variant = original.m_variant,
                    m_attach = original.m_attach,
                    m_follow = original.m_follow,
                    m_inheritParentRotation = original.m_inheritParentRotation,
                    m_inheritParentScale = original.m_inheritParentScale,
                    m_multiplyParentVisualScale = original.m_multiplyParentVisualScale,
                    m_randomRotation = original.m_randomRotation,
                    m_scale = original.m_scale,
                    m_childTransform = original.m_childTransform
                };
            }
            return new EffectList { m_effectPrefabs = effects };
        }

        internal static void Clear()
        {
            PrefabManager.OnVanillaPrefabsAvailable -= Create;
            var manager = PrefabManager.Instance;
            if (_alert != null) manager.DestroyPrefab(_alert.name);
            if (_taunt != null) manager.DestroyPrefab(_taunt.name);
            if (_death != null) manager.DestroyPrefab(_death.name);
            if (_tauntTemplate != null) UnityEngine.Object.Destroy(_tauntTemplate);
            _alert = _taunt = _death = _tauntTemplate = null;
        }
    }
}
