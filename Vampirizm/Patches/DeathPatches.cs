using HarmonyLib;
using Vampirizm.Core;

namespace Vampirizm.Patches
{
    [HarmonyPatch]
    internal static class DeathPatches
    {
        [HarmonyPrefix, HarmonyPatch(typeof(Player), "OnDeath")]
        private static void BeforeDeath(Player __instance) => __instance.GetComponent<VampireController>()?.OnDeath();
    }
}
