using HarmonyLib;
using Vampirizm.Combat;

namespace Vampirizm.Patches
{
    [HarmonyPatch]
    internal static class FriendlyPatches
    {
        [HarmonyPostfix, HarmonyPatch(typeof(BaseAI), nameof(BaseAI.IsEnemy), typeof(Character), typeof(Character))]
        private static void AfterIsEnemy(Character a, Character b, ref bool __result)
        {
            if (__result && Plugin.Instance != null && FriendlyRegistry.IsFriendlyTo(a, b)) __result = false;
        }

        [HarmonyPrefix, HarmonyPatch(typeof(MonsterAI), "SetTarget", typeof(Character))]
        private static bool BeforeSetMonsterTarget(MonsterAI __instance, Character attacker)
            => Plugin.Instance == null || !(attacker is Player) ||
               !FriendlyRegistry.IsFriendlyTo(__instance.GetComponent<Character>(), attacker);
    }
}
