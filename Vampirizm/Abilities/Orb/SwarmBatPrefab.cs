using Jotunn.Managers;
using UnityEngine;
using Vampirizm.Items;

namespace Vampirizm.Abilities.Orb
{
    internal static class SwarmBatPrefab
    {
        internal const string PrefabName = "VampirizmSwarmBat";
        private const string BasePrefab = "Bat";
        private static GameObject _prefab;

        internal static void Register() => PrefabManager.OnVanillaPrefabsAvailable += Create;

        internal static GameObject Get(float health)
        {
            if (_prefab == null) return null;
            Character character = _prefab.GetComponent<Character>();
            if (character != null) character.m_health = health;
            return _prefab;
        }

        private static void Create()
        {
            PrefabManager.OnVanillaPrefabsAvailable -= Create;
            GameObject clone = PrefabManager.Instance.CreateClonedPrefab(PrefabName, BasePrefab);
            Character character = clone != null ? clone.GetComponent<Character>() : null;
            if (character == null)
            {
                Plugin.Warn($"Orb of Vampire: creature prefab {BasePrefab} is unavailable; the orb cannot summon bats.");
                if (clone != null) Object.DestroyImmediate(clone);
                return;
            }
            // Dependents first: Tameable and Procreation reference the AI.
            DestroyAll<Procreation>(clone);
            DestroyAll<Tameable>(clone);
            DestroyAll<CharacterDrop>(clone);
            DestroyAll<Growup>(clone);
            foreach (BaseAI ai in clone.GetComponents<BaseAI>())
            {
                if (ai is MonsterAI monster)
                {
                    monster.m_sleeping = false;
                    monster.m_enableHuntPlayer = false;
                }
                ai.m_spawnMessage = "";
                ai.enabled = false;
            }
            ZNetView view = clone.GetComponent<ZNetView>();
            if (view != null) view.m_persistent = false;
            character.m_hideHud = true;
            character.m_name = "";
            character.m_faction = Character.Faction.Players;
            character.m_boss = false;
            character.m_flying = true;
            character.m_flySlowSpeed = 5f;
            character.m_flyFastSpeed = 14f;
            character.m_flyTurnSpeed = 30f;
            character.m_acceleration = 0.5f;
            character.m_health = Plugin.Instance.Settings.OrbBatHealth.Value;
            ItemVisuals.Tint(clone, new Color(1f, 0.55f, 0.55f));
            clone.AddComponent<SwarmBat>();
            PrefabManager.Instance.AddPrefab(clone);
            _prefab = clone;
        }

        private static void DestroyAll<T>(GameObject root) where T : Component
        {
            foreach (T component in root.GetComponentsInChildren<T>(true)) Object.DestroyImmediate(component);
        }
    }
}
