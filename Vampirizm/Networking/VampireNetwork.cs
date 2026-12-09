using System.Collections.Generic;
using Vampirizm.Core;

namespace Vampirizm.Networking
{
    internal static class VampireNetwork
    {
        private const string BonusPrefix = "com.igentuman.vampirizm.sacrifice.";
        private const string EssencePrefix = "com.igentuman.vampirizm.essence.";
        private static readonly int[] EssenceHashes =
            System.Array.ConvertAll(BloodEssenceProgression.Kinds, kind => (EssencePrefix + kind).GetStableHashCode());
        internal const string BloodRageKey = "com.igentuman.vampirizm.bloodrage";
        internal const string VampireKey = "com.igentuman.vampirizm.vampire";
        internal const string BloodKey = "com.igentuman.vampirizm.blood";
        internal const string HpLostKey = "com.igentuman.vampirizm.hp_lost";
        internal const string LevelKey = "com.igentuman.vampirizm.level";
        internal const string InvisibleKey = "com.igentuman.vampirizm.invisible";
        internal const string BatFormKey = "com.igentuman.vampirizm.batform";
        internal const string BatTransitionKey = "com.igentuman.vampirizm.battransition";
        internal const string DrinkTargetKey = "com.igentuman.vampirizm.drinktarget";
        private static readonly KeyValuePair<int, int> DrinkTargetHash = ZDO.GetHashZDOID(DrinkTargetKey);

        internal static void SetDrinkTarget(ZNetView view, ZDOID target)
        {
            if (view == null || !view.IsValid() || !view.IsOwner()) return;
            ZDO zdo = view.GetZDO();
            if (zdo.GetZDOID(DrinkTargetHash) != target) zdo.Set(DrinkTargetHash, target);
        }

        internal static ZDOID GetDrinkTarget(ZNetView view)
            => view != null && view.IsValid() ? view.GetZDO().GetZDOID(DrinkTargetHash) : ZDOID.None;

        internal static void SetBloodRage(ZNetView view, bool active)
        {
            if (view == null || !view.IsValid() || !view.IsOwner()) return;
            if (view.GetZDO().GetBool(BloodRageKey) != active) view.GetZDO().Set(BloodRageKey, active);
        }

        internal static bool IsBloodRage(Player player)
        {
            if (player == Player.m_localPlayer) return player.GetComponent<VampireController>()?.BloodRage?.Active == true;
            var view = player.GetComponent<ZNetView>();
            return view != null && view.IsValid() && view.GetZDO().GetBool(BloodRageKey);
        }

        internal static void SetInvisible(ZNetView view, bool invisible)
        {
            if (view == null || !view.IsValid() || !view.IsOwner()) return;
            ZDO zdo = view.GetZDO();
            if (zdo.GetBool(InvisibleKey) != invisible) zdo.Set(InvisibleKey, invisible);
        }

        internal static bool IsInvisible(Player player)
        {
            if (player == null) return false;
            var controller = player.GetComponent<VampireController>();
            if (player == Player.m_localPlayer && controller != null)
                return controller.Invisibility?.Active == true;
            var view = player.GetComponent<ZNetView>();
            return view != null && view.IsValid() && view.GetZDO().GetBool(InvisibleKey);
        }

        internal static float Bonus(Player player, string stat)
        {
            if (player == Player.m_localPlayer) return player.GetComponent<VampireController>()?.Bonus(stat) ?? 0;
            return Bonus(player?.GetComponent<ZNetView>()?.GetZDO(), stat);
        }
        internal static float Bonus(ZDO zdo, string stat)
        {
            if (zdo == null || !zdo.GetBool(VampireKey) || Plugin.Instance == null || !SacrificeBonusRules.Stats.Contains(stat)) return 0;
            float value = zdo.GetFloat(BonusPrefix + stat);
            if (!BloodRules.IsFinite(value) || value < 0) return 0;
            Plugin.Instance.AltarSettings.Current.Progression.Caps.TryGetValue(stat, out var cap);
            return System.Math.Min(value, cap ?? 100000);
        }

        internal static void Publish(ZNetView view, VampireState state, float level)
        {
            if (!view.IsValid() || !view.IsOwner()) return;
            ZDO zdo = view.GetZDO();
            foreach (string stat in SacrificeBonusRules.Stats)
            {
                float bonus = state.IsVampire ? state.Sacrifices.Bonus(stat) : 0;
                if (zdo.GetFloat(BonusPrefix + stat) != bonus) zdo.Set(BonusPrefix + stat, bonus);
            }
            foreach (var kind in BloodEssenceProgression.Kinds)
            {
                int key = EssenceHashes[(int)kind];
                int count = state.IsVampire ? state.Essences.Count(kind) : 0;
                if (zdo.GetInt(key) != count) zdo.Set(key, count);
            }
            if (zdo.GetBool(VampireKey) != state.IsVampire) zdo.Set(VampireKey, state.IsVampire);
            if (zdo.GetFloat(BloodKey) != state.Blood) zdo.Set(BloodKey, state.Blood);
            if (zdo.GetFloat(LevelKey) != level) zdo.Set(LevelKey, level);
        }

        internal static int EssenceCount(Player player, BloodEssenceKind kind)
        {
            if (player == Player.m_localPlayer && VampireController.Local is VampireController controller)
                return controller.IsActiveVampire ? controller.State.Essences.Count(kind) : 0;
            return EssenceCount(player.GetComponent<ZNetView>()?.GetZDO(), kind);
        }

        internal static int EssenceCount(ZDO zdo, BloodEssenceKind kind)
            => zdo != null && zdo.GetBool(VampireKey)
                ? BloodEssenceProgression.ClampCount(zdo.GetInt(EssenceHashes[(int)kind])) : 0;

        internal static bool IsVampire(Player player)
        {
            var controller = player.GetComponent<VampireController>();
            if (player == Player.m_localPlayer && controller != null) return controller.State.IsVampire;
            var view = player.GetComponent<ZNetView>();
            return view != null && view.IsValid() && view.GetZDO().GetBool(VampireKey);
        }

        internal static float Level(Player player)
        {
            if (player == Player.m_localPlayer)
            {
                var controller = player.GetComponent<VampireController>();
                if (controller != null) return controller.State.IsVampire ? controller.Level : 0f;
            }
            var view = player.GetComponent<ZNetView>();
            if (view == null || !view.IsValid()) return 0f;
            ZDO zdo = view.GetZDO();
            return zdo.GetBool(VampireKey) ? zdo.GetFloat(LevelKey) : 0f;
        }

        internal static void SetBatForm(ZNetView view, bool active)
        {
            if (view == null || !view.IsValid() || !view.IsOwner()) return;
            ZDO zdo = view.GetZDO();
            if (zdo.GetBool(BatFormKey) != active) zdo.Set(BatFormKey, active);
        }

        internal static void SetBatTransition(ZNetView view, long transition)
        {
            if (view == null || !view.IsValid() || !view.IsOwner()) return;
            ZDO zdo = view.GetZDO();
            if (zdo.GetLong(BatTransitionKey) != transition) zdo.Set(BatTransitionKey, transition);
        }

        internal static bool IsBatForm(Player player)
        {
            if (player == null) return false;
            var controller = player.GetComponent<VampireController>();
            if (player == Player.m_localPlayer && controller != null) return controller.BatForm?.Active == true;
            var view = player.GetComponent<ZNetView>();
            return view != null && view.IsValid() && view.GetZDO().GetBool(BatFormKey);
        }
    }
}
