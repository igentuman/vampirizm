using HarmonyLib;
using Vampirizm.Core;
using Vampirizm.Networking;

namespace Vampirizm.Patches
{
    [HarmonyPatch]
    internal static class BatFormPatches
    {
        [HarmonyPrefix, HarmonyPatch(typeof(Player), nameof(Player.StartEmote))]
        private static bool BeforeStartEmote(Player __instance, string emote)
            => __instance != Player.m_localPlayer || emote != "sit" ||
               __instance.GetComponent<VampireController>()?.BatForm.BlocksSit != true;

        [HarmonyPrefix, HarmonyPatch(typeof(Humanoid), nameof(Humanoid.UseItem))]
        private static bool BeforeUseItem(Humanoid __instance)
            => !(__instance is Player player && player == Player.m_localPlayer &&
                 player.GetComponent<VampireController>()?.BatForm.Active == true);

        [HarmonyPrefix, HarmonyPatch(typeof(Player), "Interact")]
        private static bool BeforeInteract(Player __instance)
            => __instance != Player.m_localPlayer || __instance.GetComponent<VampireController>()?.BatForm.Active != true;

        [HarmonyPrefix, HarmonyPatch(typeof(Player), "UpdatePlacement")]
        private static bool BeforeUpdatePlacement(Player __instance)
            => __instance != Player.m_localPlayer || __instance.GetComponent<VampireController>()?.BatForm.Active != true;

        [HarmonyPrefix, HarmonyPatch(typeof(Player), nameof(Player.GetBodyArmor))]
        private static bool BeforeGetBodyArmor(Player __instance, ref float __result)
        {
            if (!VampireNetwork.IsBatForm(__instance)) return true;
            __result = 0f;
            __instance.GetSEMan().ApplyArmorMods(ref __result);
            return false;
        }

        [HarmonyPrefix, HarmonyPatch(typeof(Player), "ApplyArmorDamageMods")]
        private static bool BeforeApplyArmorDamageMods(Player __instance) => !VampireNetwork.IsBatForm(__instance);

        [HarmonyPrefix, HarmonyPatch(typeof(Player), "DamageArmorDurability")]
        private static bool BeforeDamageArmorDurability(Player __instance) => !VampireNetwork.IsBatForm(__instance);
    }
}
