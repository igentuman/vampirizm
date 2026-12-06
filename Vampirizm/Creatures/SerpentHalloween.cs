using System;
using System.Linq;
using Jotunn.Entities;
using Jotunn.Managers;
using UnityEngine;
using Vampirizm.Effects;
using Object = UnityEngine.Object;

namespace Vampirizm.Creatures
{
    internal static class SerpentHalloween
    {
        internal const string PoisonMouth = "VampirizmSerpentPoisonMouth";
        internal const string FrostMouth = "VampirizmSerpentFrostMouth";
        internal const string TransformedKey = "VampirizmSerpentTransformed";
        internal const string GrowthKey = "VampirizmSerpentGrowth";
        internal const string IntroKey = "VampirizmSerpentIntro";
        internal const string SpawnedKey = "spawned_serpent_king";
        internal const float Regeneration = 5f;
        internal const float Size = 2f;
        internal const float Health = 2f;
        internal const float Cooldown = 60f;
        internal const float GrowthSeconds = 2.5f;
        internal static Mesh NeckMesh { get; private set; }
        private static GameObject _serpent;
        private static GameObject[] _originalItems;

        internal static void Register() => PrefabManager.OnVanillaPrefabsAvailable += Create;

        private static void Create()
        {
            PrefabManager.OnVanillaPrefabsAvailable -= Create;
            var manager = PrefabManager.Instance;
            _serpent = manager.GetPrefab("Serpent");
            Humanoid humanoid = _serpent != null ? _serpent.GetComponent<Humanoid>() : null;
            if (humanoid == null) { Plugin.Warn("Halloween serpent: Serpent prefab is unavailable."); return; }
            try
            {
                var renderer = _serpent.GetComponentInChildren<SkinnedMeshRenderer>(true);
                NeckMesh = SerpentHeads.CreateNeckMesh(renderer);
                GameObject poisonVisual = manager.CreateClonedPrefab("VampirizmSerpentPoisonStream", "Fader_Flamebreath_AOE");
                foreach (Aoe aoe in poisonVisual.GetComponentsInChildren<Aoe>(true)) Object.DestroyImmediate(aoe);
                foreach (Collider collider in poisonVisual.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(collider);
                TimedDestruction timeout = poisonVisual.AddComponent<TimedDestruction>();
                timeout.m_timeout = 3f;
                timeout.m_triggerOnAwake = true;
                manager.AddPrefab(poisonVisual);

                StatusEffect poisonEffect = SerpentBreathEffects.Create<SerpentPoisonEffect>(SerpentBreathEffects.PoisonName, "Poison");
                StatusEffect frostEffect = SerpentBreathEffects.Create<SerpentFrostEffect>(SerpentBreathEffects.FrostName, "Frost");
                GameObject poison = CreateBreath("VampirizmSerpentPoison", "Fader_Flamebreath", PoisonMouth,
                    poisonVisual, "sfx_fader_firebreath_out", 14f, poisonEffect);
                GameObject frost = CreateBreath("VampirizmSerpentFrost", "dragon_coldbreath", FrostMouth,
                    manager.GetPrefab("vfx_dragon_coldbreath"), "sfx_dragon_coldbreath_trailon", 30f, frostEffect);
                _originalItems = humanoid.m_defaultItems;
                humanoid.m_defaultItems = _originalItems.Concat(new[] { poison, frost }).ToArray();
                _serpent.AddComponent<SerpentHydra>();
                Plugin.LogInfo("Halloween serpent: animated side heads and poison/frost breaths registered.");
            }
            catch (Exception exception)
            {
                Plugin.Warn("Halloween serpent could not be registered: " + exception);
            }
        }

        private static GameObject CreateBreath(string name, string source, string mouth, GameObject visual, string sound, float range, StatusEffect effect)
        {
            if (visual == null) throw new InvalidOperationException("Missing breath visual for " + name);
            var manager = PrefabManager.Instance;
            GameObject prefab = manager.CreateClonedPrefab(name, source);
            var shared = prefab.GetComponent<ItemDrop>().m_itemData.m_shared;
            shared.m_damages = new HitData.DamageTypes();
            shared.m_damagesPerLevel = new HitData.DamageTypes();
            shared.m_attackStatusEffect = effect;
            shared.m_attackStatusEffectChance = 1f;
            shared.m_spawnOnHit = null;
            shared.m_spawnOnHitTerrain = null;
            shared.m_name = name;
            shared.m_aiAttackInterval = Cooldown;
            shared.m_aiAttackRange = range;
            shared.m_aiAttackRangeMin = 0f;
            shared.m_aiPrioritized = false;
            shared.m_aiPrioritizedIfAngleCheckValid = false;
            shared.m_aiAttackMaxAngle = 15f;
            shared.m_aiWhenSwiming = true;
            shared.m_aiWhenWalking = true;
            shared.m_aiWhenFlying = false;
            shared.m_startEffect = new EffectList();
            shared.m_trailStartEffect = new EffectList();
            shared.m_triggerEffect = new EffectList
            {
                m_effectPrefabs = new[]
                {
                    new EffectList.EffectData { m_prefab = visual, m_attach = true },
                    new EffectList.EffectData { m_prefab = manager.GetPrefab(sound) }
                }
            };
            Attack attack = shared.m_attack;
            attack.m_attackAnimation = "taunt";
            attack.m_attackOriginJoint = mouth;
            attack.m_attackType = Attack.AttackType.Horizontal;
            attack.m_attackRange = range;
            attack.m_attackHeight = 0f;
            attack.m_attackOffset = 0f;
            attack.m_speedFactor = 0f;
            attack.m_speedFactorRotation = 1f;
            attack.m_hitThroughWalls = false;
            attack.m_attackProjectile = null;
            attack.m_spawnOnTrigger = null;
            attack.m_spawnOnHit = null;
            ItemManager.Instance.AddItem(new CustomItem(prefab, false));
            return prefab;
        }

        internal static double GetTime(ZDO data, string key) => data.GetLong(key) / (double)TimeSpan.TicksPerSecond;
        internal static void SetTime(ZDO data, string key, double seconds) => data.Set(key, (long)(seconds * TimeSpan.TicksPerSecond));

        internal static string CooldownKey(ItemDrop.ItemData item)
        {
            string origin = item?.m_shared.m_attack.m_attackOriginJoint;
            return origin == PoisonMouth || origin == FrostMouth ? origin + "Ready" : null;
        }

        internal static bool IsTransformed(Character character)
        {
            return character.GetComponent<SerpentHydra>() != null &&
                character.GetComponent<ZNetView>()?.GetZDO()?.GetBool(TransformedKey) == true;
        }

        internal static void Clear()
        {
            PrefabManager.OnVanillaPrefabsAvailable -= Create;
            if (_serpent != null && _originalItems != null)
                _serpent.GetComponent<Humanoid>().m_defaultItems = _originalItems;
            if (NeckMesh != null) Object.Destroy(NeckMesh);
            NeckMesh = null;
            _serpent = null;
            _originalItems = null;
        }
    }

    [DefaultExecutionOrder(1000)]
    internal sealed class SerpentHydra : MonoBehaviour
    {
        private Humanoid _character;
        private MonsterAI _ai;
        private ZNetView _view;
        private Vector3 _normalScale;
        private SerpentHeads _heads;
        private float _nextTransformRequest;
        private bool _soundsApplied;

        private void Start()
        {
            Initialize();
            if (_view.GetZDO()?.GetBool(SerpentHalloween.TransformedKey) == true)
                ApplyBossSounds();
        }

        private void Initialize()
        {
            if (_character != null) return;
            _character = GetComponent<Humanoid>();
            _ai = GetComponent<MonsterAI>();
            _view = GetComponent<ZNetView>();
            _normalScale = transform.localScale;
            _heads = new SerpentHeads(_character, SerpentHalloween.NeckMesh);
        }

        internal void Alerted()
        {
            Initialize();
            if (!_view.IsValid() || !_view.IsOwner() || _character.IsDead() || _character.GetHealth() <= 0f) return;
            ZDO data = _view.GetZDO();
            if (Hunts.BloodHuntServer.IsTarget(data) || data.GetBool(SerpentHalloween.TransformedKey)) return;
            if (ZoneSystem.instance == null || ZRoutedRpc.instance == null) return;
            if (ZoneSystem.instance.GetGlobalKey(SerpentHalloween.SpawnedKey, out string selected) &&
                selected != data.m_uid.ToString()) return;
            if (Time.time < _nextTransformRequest) return;
            _nextTransformRequest = Time.time + 2f;
            Networking.SerpentKingNetwork.Request(data.m_uid);
        }

        internal void Transform()
        {
            Initialize();
            if (!_view.IsValid() || !_view.IsOwner() || _character.IsDead() || _character.GetHealth() <= 0f) return;
            ZDO data = _view.GetZDO();
            if (Hunts.BloodHuntServer.IsTarget(data) || data.GetBool(SerpentHalloween.TransformedKey)) return;
            float max = _character.GetMaxHealth();
            float health = _character.GetHealth();
            data.Set(SerpentHalloween.TransformedKey, true);
            SerpentHalloween.SetTime(data, SerpentHalloween.GrowthKey, ZNet.instance.GetTimeSeconds());
            _character.SetMaxHealth(max * SerpentHalloween.Health);
            _character.SetHealth(health * SerpentHalloween.Health);
            ApplyBossSettings();
        }

        private void ApplyBossSettings()
        {
            ApplyBossSounds();
            if (!_character.m_boss)
            {
                EnemyHud.instance?.RemoveCharacterHud(_character);
                _character.m_boss = true;
                _character.m_name = "$enemy_vampirizm_serpent_king";
                _character.m_dontHideBossHud = true;
            }
            if (!_view.IsOwner()) return;
            if (_ai.DespawnInDay()) _ai.SetDespawnInDay(false);
            if (_ai.IsEventCreature()) _ai.SetEventCreature(false);
            _view.GetZDO().Persistent = true;
            if (ZNet.instance.IsServer() && ZoneSystem.instance != null &&
                !ZoneSystem.instance.GetGlobalKey(SerpentHalloween.SpawnedKey))
                ZoneSystem.instance.SetGlobalKey(SerpentHalloween.SpawnedKey);
        }

        private void ApplyBossSounds()
        {
            if (_soundsApplied) return;
            Audio.SerpentSounds.Apply(_character, _ai);
            _soundsApplied = true;
        }

        private void FixedUpdate() => Regenerate(Time.fixedDeltaTime);

        internal void Regenerate(float dt)
        {
            Initialize();
            if (!_view.IsValid() || !_view.IsOwner() || _character.IsDead() || _character.GetHealth() <= 0f ||
                !_view.GetZDO().GetBool(SerpentHalloween.TransformedKey)) return;
            _character.Heal(SerpentHalloween.Regeneration * dt, false);
        }

        internal bool UpdateIntro()
        {
            Initialize();
            if (!_view.IsValid() || !_view.IsOwner() || _character.IsDead()) return false;
            ZDO data = _view.GetZDO();
            if (!data.GetBool(SerpentHalloween.TransformedKey))
            {
                if (!_ai.IsAlerted()) return false;
                Alerted();
                if (!data.GetBool(SerpentHalloween.TransformedKey)) return false;
            }
            ApplyBossSettings();
            double intro = SerpentHalloween.GetTime(data, SerpentHalloween.IntroKey);
            if (intro > 0) return ZNet.instance.GetTimeSeconds() < intro;
            if (_character.InAttack()) return false;
            var taunt = _character.GetInventory().GetAllItems().FirstOrDefault(item => item.m_dropPrefab != null && item.m_dropPrefab.name == "Serpent_taunt");
            if (taunt == null) return false;
            _character.EquipItem(taunt);
            if (!_character.StartAttack(_ai.GetTargetCreature(), false)) return false;
            SerpentHalloween.SetTime(data, SerpentHalloween.IntroKey, ZNet.instance.GetTimeSeconds() + 6.3);
            _ai.StopMoving();
            return true;
        }

        internal bool CanBreathe(ItemDrop.ItemData item)
        {
            Initialize();
            string key = SerpentHalloween.CooldownKey(item);
            if (key == null) return true;
            if (!_view.IsValid() || !_view.IsOwner()) return false;
            ZDO data = _view.GetZDO();
            double now = ZNet.instance.GetTimeSeconds();
            return data.GetBool(SerpentHalloween.TransformedKey) && SerpentHalloween.GetTime(data, SerpentHalloween.IntroKey) > 0 &&
                now >= SerpentHalloween.GetTime(data, SerpentHalloween.IntroKey) && now >= SerpentHalloween.GetTime(data, key);
        }

        internal void AttackStarted(ItemDrop.ItemData item)
        {
            string key = SerpentHalloween.CooldownKey(item);
            if (key != null && _view.IsValid() && _view.IsOwner())
                SerpentHalloween.SetTime(_view.GetZDO(), key, ZNet.instance.GetTimeSeconds() + SerpentHalloween.Cooldown);
        }

        internal void SyncCooldowns()
        {
            Initialize();
            if (!_view.IsValid() || !_view.IsOwner()) return;
            double now = ZNet.instance.GetTimeSeconds();
            foreach (var item in _character.GetInventory().GetAllItems())
            {
                string key = SerpentHalloween.CooldownKey(item);
                if (key == null) continue;
                float remaining = (float)Math.Max(0, SerpentHalloween.GetTime(_view.GetZDO(), key) - now);
                item.m_lastAttackTime = Time.time - SerpentHalloween.Cooldown + remaining;
            }
        }

        private void LateUpdate()
        {
            Initialize();
            if (!_view.IsValid() || ZNet.instance == null) return;
            ZDO data = _view.GetZDO();
            if (!data.GetBool(SerpentHalloween.TransformedKey)) return;
            ApplyBossSettings();
            float growth = Mathf.Clamp01((float)(ZNet.instance.GetTimeSeconds() - SerpentHalloween.GetTime(data, SerpentHalloween.GrowthKey)) / SerpentHalloween.GrowthSeconds);
            float progress = Mathf.SmoothStep(0f, 1f, growth);
            transform.localScale = _normalScale * Mathf.Lerp(1f, SerpentHalloween.Size, progress);
            _heads.Update(progress);
        }

        private void OnDestroy() => _heads?.Destroy();
    }
}
