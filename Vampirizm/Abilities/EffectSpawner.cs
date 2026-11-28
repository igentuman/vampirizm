using System.Collections.Generic;
using Jotunn.Managers;
using UnityEngine;

namespace Vampirizm.Abilities
{
    internal static class EffectSpawner
    {
        private const float EffectLifetime = 10f;
        private static readonly Dictionary<string, GameObject> Prefabs = new Dictionary<string, GameObject>();
        private static readonly Dictionary<string, GameObject> LocalCopies = new Dictionary<string, GameObject>();
        private static GameObject _templateRoot;

        internal static void Spawn(string name, Vector3 point, Quaternion rotation, float scale, bool local)
        {
            GameObject prefab = Find(name);
            if (prefab == null) return;
            bool networked = prefab.GetComponent<ZNetView>() != null;
            if (networked && !local) return;
            Instantiate(prefab, point, rotation, scale, networked);
        }

        internal static void SpawnLocalCopy(string name, string excludedMaterial, Vector3 point, Quaternion rotation, float scale)
        {
            GameObject template = LocalCopy(name, excludedMaterial);
            if (template != null) Instantiate(template, point, rotation, scale, false);
        }

        internal static void SpawnLocalSound(string name, Vector3 point, float volume, AudioClip clip = null)
        {
            GameObject template = LocalCopy(name, null);
            if (template == null) return;
            GameObject effect = Object.Instantiate(template, _templateRoot.transform);
            AudioClip[] clips = clip != null ? new[] { clip } : null;
            foreach (ZSFX sound in effect.GetComponentsInChildren<ZSFX>(true))
            {
                sound.m_minVol *= volume;
                sound.m_maxVol *= volume;
                if (clips != null) sound.m_audioClips = clips;
            }
            foreach (AudioSource source in effect.GetComponentsInChildren<AudioSource>(true))
            {
                source.volume *= volume;
                if (clip != null) source.clip = clip;
            }
            effect.transform.position = point;
            effect.transform.SetParent(null, true);
            Object.Destroy(effect, EffectLifetime);
        }

        private static void Instantiate(GameObject prefab, Vector3 point, Quaternion rotation, float scale, bool networked)
        {
            GameObject effect = Object.Instantiate(prefab, point, rotation);
            if (scale != 1f)
            {
                effect.transform.localScale *= scale;
                foreach (ParticleSystem particles in effect.GetComponentsInChildren<ParticleSystem>())
                {
                    ParticleSystem.MainModule main = particles.main;
                    main.scalingMode = ParticleSystemScalingMode.Hierarchy;
                }
            }
            if (networked) EnsureTimedDestruction(effect);
            else Object.Destroy(effect, EffectLifetime);
        }

        private static void EnsureTimedDestruction(GameObject effect)
        {
            TimedDestruction timed = effect.GetComponent<TimedDestruction>();
            if (timed != null && timed.m_triggerOnAwake) return;
            if (timed == null) timed = effect.AddComponent<TimedDestruction>();
            timed.Trigger(EffectLifetime);
        }

        internal static void SpawnAll(string names, Vector3 point, bool local)
        {
            if (string.IsNullOrEmpty(names)) return;
            foreach (string name in names.Split(',')) Spawn(name, point, Quaternion.identity, 1f, local);
        }

        internal static void SpawnRandom(string names, Vector3 point, bool local)
        {
            if (string.IsNullOrEmpty(names)) return;
            string[] list = names.Split(',');
            Spawn(list[Random.Range(0, list.Length)], point, Quaternion.identity, 1f, local);
        }

        private static GameObject LocalCopy(string name, string excludedMaterial)
        {
            string key = name?.Trim() + "|" + excludedMaterial;
            if (LocalCopies.TryGetValue(key, out GameObject cached))
            {
                if (cached != null) return cached;
                if (ReferenceEquals(cached, null)) return null;
            }
            GameObject prefab = Find(name);
            GameObject copy = null;
            if (prefab != null)
            {
                if (_templateRoot == null)
                {
                    _templateRoot = new GameObject("Vampirizm effect templates");
                    _templateRoot.SetActive(false);
                    Object.DontDestroyOnLoad(_templateRoot);
                }
                copy = Object.Instantiate(prefab, _templateRoot.transform);
                copy.name = prefab.name;
                foreach (ZNetView view in copy.GetComponentsInChildren<ZNetView>(true)) Object.DestroyImmediate(view);
                if (!string.IsNullOrEmpty(excludedMaterial))
                {
                    foreach (ParticleSystemRenderer renderer in copy.GetComponentsInChildren<ParticleSystemRenderer>(true))
                    {
                        if (renderer == null || renderer.gameObject == copy || !UsesMaterial(renderer, excludedMaterial)) continue;
                        Object.DestroyImmediate(renderer.gameObject);
                    }
                }
            }
            LocalCopies[key] = copy;
            return copy;
        }

        private static bool UsesMaterial(Renderer renderer, string keyword)
        {
            foreach (Material material in renderer.sharedMaterials)
            {
                if (material != null && material.name.IndexOf(keyword, System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
            }
            return false;
        }

        private static GameObject Find(string name)
        {
            name = name?.Trim();
            if (string.IsNullOrEmpty(name)) return null;
            if (Prefabs.TryGetValue(name, out GameObject cached))
            {
                if (cached != null) return cached;
                if (ReferenceEquals(cached, null)) return null;
            }
            GameObject prefab = PrefabManager.Instance.GetPrefab(name);
            if (prefab == null) Plugin.Warn($"Effect prefab '{name}' not found.");
            Prefabs[name] = prefab;
            return prefab;
        }
    }
}
