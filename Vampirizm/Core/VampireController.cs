using UnityEngine;
using Vampirizm.Abilities;
using Vampirizm.Abilities.Orb;
using Vampirizm.Controls;
using Vampirizm.Creatures;
using Vampirizm.Effects;
using Vampirizm.Feeding;
using Vampirizm.Networking;
using Vampirizm.Persistence;
using Vampirizm.Skills;
using Vampirizm.Visuals;

namespace Vampirizm.Core
{
    public sealed class VampireController : MonoBehaviour
    {
        private const string ConversionKey = "become_vampire";

        private Player _player;
        private ZNetView _view;
        private bool _loaded;
        private bool _preserveSave;
        private float _refreshTimer;
        private float _regenTimer;
        private readonly SunlightController _sun = new SunlightController();
        private readonly SilverContactController _silver = new SilverContactController();
        private readonly UlvEncounters _ulvEncounters = new UlvEncounters();
        private VampireAppearance _appearance;
        internal VampireState State { get; private set; } = new VampireState();
        internal DrainAbility Drain { get; private set; }
        internal DrainVisual DrainVisual { get; private set; }
        internal DashAbility Dash { get; private set; }
        internal InvisibilityAbility Invisibility { get; private set; }
        internal BatFormAbility BatForm { get; private set; }
        internal BloodRageAbility BloodRage { get; private set; }
        internal OrbCaster Orb { get; private set; }
        internal bool CanPersist => _loaded && !_preserveSave && IsLocalOwner;
        internal bool CanChange => CanPersist && !_player.IsDead() && !Building.BloodAltarRitualEffect.Locked;
        internal bool IsActiveVampire => _loaded && State.IsVampire && IsLocalOwner && Plugin.Instance != null;
        internal float Level => VampirismSkill.Level(_player);
        internal float Capacity => Plugin.Instance.Settings.Capacity(Level) + Bonus("max_blood_flat");
        internal float Bonus(string stat) => IsActiveVampire ? State.Sacrifices.Bonus(stat) : 0f;
        internal float EssenceBonus(BloodEssenceKind kind, float perJar)
            => IsActiveVampire ? State.Essences.Bonus(kind, perJar, BloodRage.Active) : 0f;
        internal float EssenceEitrMultiplier
            => BloodRage.Active ? 1f : 1f + 0.01f * State.Essences.Count(BloodEssenceKind.Asksvin);
        internal bool SunExposed => IsActiveVampire && _sun.Exposed;
        internal static VampireController Local
            => Player.m_localPlayer != null ? Player.m_localPlayer.GetComponent<VampireController>() : null;
        private bool IsLocalOwner => _player == Player.m_localPlayer && _view != null &&
            _view.IsValid() && _view.IsOwner();

        internal static VampireController Ensure(Player player)
            => player.GetComponent<VampireController>() ?? player.gameObject.AddComponent<VampireController>();

        private void Awake()
        {
            _player = GetComponent<Player>();
            _view = GetComponent<ZNetView>();
            _appearance = new VampireAppearance(_player);
            Drain = new DrainAbility(_player, this);
            DrainVisual = new DrainVisual(_player);
            Dash = new DashAbility(_player, this);
            Invisibility = new InvisibilityAbility(_player, this);
            BatForm = new BatFormAbility(_player, this);
            BloodRage = new BloodRageAbility(_player, this);
            Orb = new OrbCaster(_player, this);
        }

        private void OnDisable()
        {
            Building.BloodAltarRitualEffect.Cancel(_player);
            BloodRage?.End();
            _appearance?.Clear();
            Dash?.End();
            Invisibility?.End(false);
            BatForm?.End();
        }

        private void OnDestroy()
        {
            BloodRage?.End();
            _appearance?.Clear();
            Drain?.End();
            Dash?.End();
            Invisibility?.End(false);
            BatForm?.End();
            Orb?.End(true);
        }

        internal void LoadState()
        {
            SaveReadResult result = VampireSaveData.Read(_player.m_customData, out VampireState state);
            State = state;
            _preserveSave = result == SaveReadResult.Invalid || result == SaveReadResult.UnsupportedVersion;
            _loaded = true;
            _ulvEncounters.Load(_player.m_customData);
            // The custom save entry is first written on conversion and survives a cure.
            if (_player == Player.m_localPlayer && (result == SaveReadResult.Loaded || result == SaveReadResult.Migrated))
                RecordConversion();
            if (IsLocalOwner)
            {
                VampireNetwork.SetBatTransition(_view, 0L);
                VampireNetwork.SetBatForm(_view, false);
                VampireNetwork.SetDrinkTarget(_view, ZDOID.None);
                BloodRage.End();
                Invisibility.End();
            }
            if (_preserveSave) Plugin.Warn($"Vampirism save: {result}. Original data preserved; changes disabled for this character.");
        }

        private void Update()
        {
            if (Plugin.Instance == null) return;
            if (!IsLocalOwner)
            {
                BatForm.Update(Time.deltaTime);
                if (Building.BloodAltarRitualEffect.IsPlaying(_player)) return;
                BloodRage.UpdateRemote();
                Invisibility.UpdateRemote();
                DrainVisual.Update();
                return;
            }
            if (!_loaded) LoadState();
            Drain.Update();
            DrainVisual.Update();
            Dash.Update();
            Invisibility.UpdateLocal(Time.unscaledDeltaTime);
            BatForm.Update(Time.deltaTime);
            Orb.Update();
            BloodRage.UpdateLocal();
            if (IsActiveVampire)
            {
                if (_player.HaveUniqueKey(ConversionKey)) _ulvEncounters.Update(_player, Time.deltaTime);
                if (!Building.BloodAltarRitualEffect.Locked) ReadActions();
            }
            _refreshTimer -= Time.unscaledDeltaTime;
            if (_refreshTimer > 0f) return;
            _refreshTimer = 1f;
            SaveState();
        }

        private void LateUpdate()
        {
            Invisibility?.UpdateVisual();
            if (Plugin.Instance != null && SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
            {
                _appearance?.Update();
                if (!Building.BloodAltarRitualEffect.IsPlaying(_player)) BloodRage?.UpdateVisual();
                BatForm?.UpdateVisual();
            }
        }

        private void ReadActions()
        {
            if (BatForm.IsTransforming) return;
            if (VampireInput.Pressed(_player, VampireAction.BloodRage)) BloodRage.Toggle();
            if (VampireInput.Pressed(_player, VampireAction.Dash)) Dash.TryStart();
            if (VampireInput.Pressed(_player, VampireAction.Invisibility))
                Invisibility.Toggle();
            if (VampireInput.Pressed(_player, VampireAction.BatForm)) BatForm.Toggle();
        }

        internal void SaveState()
        {
            if (!_loaded || _preserveSave || !IsLocalOwner || Plugin.Instance == null) return;
            if (State.IsVampire) State.Normalize(Capacity);
            if (State.IsVampire || _player.m_customData.ContainsKey(VampireSaveData.Key))
            {
                _player.m_customData[VampireSaveData.Key] = VampireSaveData.Serialize(State);
                _ulvEncounters.Save(_player.m_customData);
            }
            VampireNetwork.Publish(_view, State, State.IsVampire ? Level : 0f);
        }

        internal bool Convert()
        {
            if (!CanChange || State.IsVampire) return false;
            if (Level < 1f) VampirismSkill.SetLevel(_player, 1f);
            State.Convert(Capacity, Plugin.Instance.Settings.InitialBloodFraction.Value);
            _player.ClearFood();
            SaveState();
            RecordConversion();
            return true;
        }

        private void RecordConversion()
        {
            if (!_player.HaveUniqueKey(ConversionKey)) _player.AddUniqueKey(ConversionKey);
        }

        internal bool Cure()
        {
            if (!CanPersist || _player.IsDead() || !State.IsVampire) return false;
            Building.BloodAltarRitualEffect.Cancel(_player);
            BloodRage.End();
            State.Cure();
            Drain.End();
            Dash.End();
            Invisibility.End();
            BatForm.End();
            Orb.End(false);
            SlimeProtection.Remove(_player);
            _sun.Reset();
            _silver.Reset();
            SaveState();
            return true;
        }

        internal bool SpendBlood(float amount)
        {
            if (!CanChange || !State.IsVampire) return false;
            if (amount <= 0f) return true;
            if (!State.TrySpend(amount)) return false;
            SaveState();
            return true;
        }

        internal float AddBlood(float amount)
        {
            if (!CanPersist || _player.IsDead()) return 0f;
            float accepted = State.AddBlood(amount, Capacity);
            SaveState();
            return accepted;
        }

        internal void OnDeath()
        {
            if (!IsActiveVampire || !CanPersist) return;
            Building.BloodAltarRitualEffect.Cancel(_player);
            BloodRage.End();
            State.LoseOnDeath(Plugin.Instance.Settings.DeathBloodKept.Value);
            SaveState();
        }

        internal void TickFood(float dt)
        {
            if (!IsActiveVampire || !CanPersist || _player.IsDead())
            {
                _sun.Reset();
                _silver.Reset();
                return;
            }
            SlimeProtection.Tick(_player);
            _sun.Tick(_player, dt);
            _silver.Tick(_player, dt);
            var settings = Plugin.Instance.Settings;
            TickVampireFood(dt, settings.FoodBurnMultiplier.Value);
            State.Drain(BloodRules.PassiveDrain(settings.DrainPerMinute.Value, dt, Game.m_foodRate));
            _regenTimer += dt;
            if (_regenTimer < 10f) return;
            _regenTimer = 0f;
            float heal = BloodRules.StatBonus(State.Blood, Capacity, settings.RegenPerBlood.Value);
            if (heal <= 0f) return;
            float multiplier = 1f;
            _player.GetSEMan().ModifyHealthRegen(ref multiplier);
            _player.Heal(heal * multiplier);
        }

        private void TickVampireFood(float dt, float burnMultiplier)
        {
            VampireFood.Rewrap(_player);
            var foods = _player.GetFoods();
            float extra = dt * Game.m_foodRate * (burnMultiplier - 1f);
            if (extra <= 0f) return;
            foreach (Player.Food food in foods)
            {
                if (food.m_name != Items.BloodyStew.PrefabName && !Items.VampireFoods.IsFoodId(food.m_name)) food.m_time -= extra;
            }
        }

        internal void ApplyFoodValues(ref float hp, ref float stamina, ref float eitr)
        {
            if (!IsActiveVampire) return;
            var settings = Plugin.Instance.Settings;
            float capacity = Capacity;
            hp += Bonus("max_health_flat");
            stamina += Bonus("max_stamina_flat");
            eitr += Bonus("max_eitr_flat");
            hp += BloodRules.StatBonus(State.Blood, capacity, settings.HealthPerBlood.Value);
            stamina += BloodRules.StatBonus(State.Blood, capacity, settings.StaminaPerBlood.Value);
            eitr += settings.MaxEitr(Level) + Items.VampireFoods.EitrBonus(_player);
            hp *= 1f + EssenceBonus(BloodEssenceKind.Moose, 0.02f);
            stamina *= 1f + EssenceBonus(BloodEssenceKind.Berserker, 0.01f);
        }

        internal void ApplyEitrRegen()
        {
            if (!IsActiveVampire) return;
            var settings = Plugin.Instance.Settings;
            float regen = settings.EitrRegen(Level);
            if (regen <= 0f && (Items.VampireFoods.EitrBonus(_player) > 0f || Bonus("max_eitr_flat") > 0f)) regen = settings.EitrRegenBase.Value;
            regen *= 1f + Items.VampireFoods.EitrRegenBonus(_player);
            regen += Bonus("eitr_regen_flat");
            regen *= EssenceEitrMultiplier;
            _player.m_eiterRegen = EitrRules.VanillaRegenBase(regen, _player.GetEitr(), _player.GetMaxEitr());
        }

        internal bool SetLevel(float level)
        {
            if (!CanChange || !State.IsVampire) return false;
            VampirismSkill.SetLevel(_player, level);
            SaveState();
            return true;
        }
    }
}
