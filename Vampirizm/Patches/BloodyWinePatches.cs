using HarmonyLib;
using Vampirizm.Effects;

namespace Vampirizm.Patches
{
    [HarmonyPatch]
    internal static class BloodyWinePatches
    {
        [HarmonyPostfix, HarmonyPatch(typeof(Player), "GetTotalFoodValue")]
        private static void AfterGetTotalFoodValue(Player __instance, ref float eitr)
        {
            if (BloodyWineEffect.IsActive(__instance)) eitr += BloodyWineEffect.EitrCapacity;
        }
    }
}
