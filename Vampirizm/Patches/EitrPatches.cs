using HarmonyLib;
using Vampirizm.Core;

namespace Vampirizm.Patches
{
    [HarmonyPatch]
    internal static class EitrPatches
    {
        [HarmonyPrefix, HarmonyPatch(typeof(Player), "UpdateStats", typeof(float))]
        private static void BeforeUpdateStats(Player __instance, out float __state) => __state = __instance.m_eiterRegen;

        [HarmonyPostfix, HarmonyPatch(typeof(Player), "UpdateFood")]
        private static void AfterUpdateFood(Player __instance, bool forceUpdate)
        {
            if (forceUpdate || __instance != Player.m_localPlayer) return;
            var controller = __instance.GetComponent<VampireController>();
            if (controller != null && controller.IsActiveVampire) controller.ApplyEitrRegen();
        }

        [HarmonyPostfix, HarmonyPatch(typeof(Player), "UpdateStats", typeof(float))]
        private static void AfterUpdateStats(Player __instance, float __state) => __instance.m_eiterRegen = __state;
    }
}
