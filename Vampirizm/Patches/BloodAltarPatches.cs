using System.Linq;
using HarmonyLib;
using UnityEngine;
using Vampirizm.Building;
using Vampirizm.Core;
using Vampirizm.Feeding;

namespace Vampirizm.Patches
{
    [HarmonyPatch]
    internal static class BloodAltarDeathPatches
    {
        internal struct FatalCandidate { internal bool Eligible; internal float Health; internal ZDOID Victim; internal Player Killer; internal Vector3 Point; }
        [HarmonyPrefix, HarmonyPatch(typeof(Character), nameof(Character.ApplyDamage))]
        private static void BeforeDamage(Character __instance, HitData hit, out FatalCandidate __state)
        {
            __state = default;
            var view = __instance.GetComponent<ZNetView>();
            if (view == null || !view.IsValid() || !view.IsOwner() || !(hit?.GetAttacker() is Player killer)) return;
            var policy = Plugin.Instance.AltarSettings.Current.BloodSacrifice;
            if (!DonorRegistry.IsEligibleDonor(__instance, policy.AllowTamed)) return;
            __state = new FatalCandidate { Eligible = true, Health = __instance.GetHealth(), Victim = view.GetZDO().m_uid, Killer = killer, Point = __instance.transform.position };
        }
        [HarmonyPostfix, HarmonyPatch(typeof(Character), nameof(Character.ApplyDamage))]
        private static void AfterDamage(Character __instance, FatalCandidate __state)
        {
            if (!__state.Eligible || __state.Health <= 0 || __instance.GetHealth() > 0 || __state.Killer == null) return;
            var point = __state.Point;
            var settings = Plugin.Instance.AltarSettings.Current;
            long killer = __state.Killer.GetPlayerID();
            var altar = BloodAltarInteraction.Instances.Where(a => a != null && !a.Recovery &&
                BloodAltarRules.CanSacrifice(a.State, killer, (a.transform.position - point).sqrMagnitude, settings.BloodSacrifice.RadiusM))
                .OrderBy(a => (a.transform.position - point).sqrMagnitude).ThenBy(a => a.State.AltarId, System.StringComparer.Ordinal).FirstOrDefault();
            altar?.ReportDeath(__state.Victim, __state.Killer, point);
        }
    }
    [HarmonyPatch(typeof(WearNTear), "Destroy")]
    internal static class BloodAltarDestructionPatch
    {
        private static bool Prefix(WearNTear __instance)
        {
            var altar = __instance.GetComponent<BloodAltarInteraction>();
            return altar == null || altar.TransferRecovery();
        }
    }
    [HarmonyPatch(typeof(ZNetScene), nameof(ZNetScene.Destroy), typeof(GameObject))]
    internal static class BloodAltarNetworkDestructionPatch
    {
        private static bool Prefix(GameObject go)
        {
            var altar = go != null ? go.GetComponent<BloodAltarInteraction>() : null;
            return altar == null || altar.TransferRecovery();
        }
    }
    [HarmonyPatch]
    internal static class BloodAltarActionPatches
    {
        private static bool Locked(Component component) => component == Player.m_localPlayer && BloodAltarRitualEffect.Locked;
        [HarmonyPrefix, HarmonyPriority(Priority.First), HarmonyPatch(typeof(Humanoid), nameof(Humanoid.StartAttack))]
        private static bool Attack(Humanoid __instance, ref bool __result)
        { if (!Locked(__instance)) return true; __result = false; return false; }
        [HarmonyPrefix, HarmonyPriority(Priority.First), HarmonyPatch(typeof(Humanoid), nameof(Humanoid.UseItem))]
        private static bool Use(Humanoid __instance) => !Locked(__instance);
        [HarmonyPrefix, HarmonyPatch(typeof(Character), nameof(Character.Jump))]
        private static bool Jump(Character __instance) => !Locked(__instance);
        [HarmonyPostfix, HarmonyPatch(typeof(Player), nameof(Player.InAttack))]
        private static void InAttack(Player __instance, ref bool __result) { if (Locked(__instance)) __result = true; }
        [HarmonyPrefix, HarmonyPatch(typeof(Player), "Dodge")]
        private static bool Dodge(Player __instance) => !Locked(__instance);
    }
}
