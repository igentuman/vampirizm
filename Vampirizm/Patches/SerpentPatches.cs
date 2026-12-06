using HarmonyLib;
using UnityEngine;
using Vampirizm.Creatures;

namespace Vampirizm.Patches
{
    [HarmonyPatch(typeof(ZoneSystem), "Start")]
    internal static class SerpentKingNetworkPatch
    {
        private static void Postfix() => Networking.SerpentKingNetwork.Register();
    }

    [HarmonyPatch(typeof(BaseAI), "MoveAwayAndDespawn")]
    internal static class SerpentKingDespawnPatch
    {
        private static bool Prefix(BaseAI __instance) =>
            !SerpentHalloween.IsTransformed(__instance.GetComponent<Character>());
    }

    [HarmonyPatch(typeof(BaseAI), "UpdateRegeneration")]
    internal static class SerpentKingRegenerationPatch
    {
        private static bool Prefix(BaseAI __instance) =>
            !SerpentHalloween.IsTransformed(__instance.GetComponent<Character>());
    }

    [HarmonyPatch(typeof(BaseAI), "SetAlerted")]
    internal static class SerpentAlertPatch
    {
        private static void Postfix(BaseAI __instance, bool alert)
        {
            if (alert) __instance.GetComponent<SerpentHydra>()?.Alerted();
        }
    }

    [HarmonyPatch(typeof(Character), nameof(Character.GetMaxHealthBase))]
    internal static class SerpentHealthPatch
    {
        private static void Postfix(Character __instance, ref float __result)
        {
            if (SerpentHalloween.IsTransformed(__instance)) __result *= SerpentHalloween.Health;
        }
    }

    [HarmonyPatch(typeof(MonsterAI), nameof(MonsterAI.UpdateAI))]
    internal static class SerpentIntroPatch
    {
        private static bool Prefix(MonsterAI __instance, ref bool __result)
        {
            var hydra = __instance.GetComponent<SerpentHydra>();
            if (hydra == null || !hydra.UpdateIntro()) return true;
            __instance.StopMoving();
            __result = true;
            return false;
        }
    }

    [HarmonyPatch(typeof(Humanoid), nameof(Humanoid.EquipBestWeapon))]
    internal static class SerpentCooldownPatch
    {
        private static void Prefix(Humanoid __instance) => __instance.GetComponent<SerpentHydra>()?.SyncCooldowns();
    }

    [HarmonyPatch(typeof(Humanoid), nameof(Humanoid.StartAttack))]
    internal static class SerpentBreathPatch
    {
        private static bool Prefix(Humanoid __instance, ref bool __result, out ItemDrop.ItemData __state)
        {
            __state = null;
            var hydra = __instance.GetComponent<SerpentHydra>();
            if (hydra == null) return true;
            __state = __instance.GetCurrentWeapon();
            Audio.SerpentSounds.ApplyTaunt(__instance, __state);
            if (hydra.CanBreathe(__state)) return true;
            __result = false;
            return false;
        }

        private static void Postfix(Humanoid __instance, bool __result, ItemDrop.ItemData __state)
        {
            if (__result && __state != null) __instance.GetComponent<SerpentHydra>()?.AttackStarted(__state);
        }
    }

    [HarmonyPatch(typeof(Attack), "GetMeleeAttackDir")]
    internal static class SerpentBreathAimPatch
    {
        private static void Postfix(Humanoid ___m_character, ItemDrop.ItemData ___m_weapon,
            Transform originJoint, ref Vector3 attackDir)
        {
            if (SerpentHalloween.CooldownKey(___m_weapon) == null || originJoint == null ||
                ___m_character.GetComponent<SerpentHydra>() == null) return;
            var ai = ___m_character.GetComponent<MonsterAI>();
            Character target = ai.GetTargetCreature();
            StaticTarget structure = ai.GetStaticTarget();
            if (target == null && structure == null) return;
            Vector3 point = target != null ? target.GetCenterPoint() : structure.GetCenter();
            Vector3 direction = point - originJoint.position;
            if (direction.sqrMagnitude > .001f) attackDir = direction.normalized;
        }
    }
}
