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
    }
}
