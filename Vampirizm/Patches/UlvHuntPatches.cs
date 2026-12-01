using HarmonyLib;
using Vampirizm.Creatures;
using Vampirizm.Networking;

namespace Vampirizm.Patches
{
    [HarmonyPatch]
    internal static class UlvHuntPatches
    {
        [HarmonyPrefix, HarmonyPatch(typeof(BaseAI), "FindEnemy")]
        private static bool BeforeFindEnemy(BaseAI __instance, ZNetView ___m_nview, ref Character __result)
        {
            if (!TryGetQuarryId(___m_nview, out ZDOID id)) return true;
            Player quarry = ResolveQuarry(__instance, id);
            if (quarry == null) return true;

            __result = quarry;
            return false;
        }

        [HarmonyPostfix, HarmonyPatch(typeof(MonsterAI), nameof(MonsterAI.HuntPlayer))]
        private static void AfterHuntPlayer(MonsterAI __instance, ZNetView ___m_nview, ref bool __result)
        {
            if (TryGetQuarryId(___m_nview, out ZDOID id))
                __result = ResolveQuarry(__instance, id) != null;
        }

        private static bool TryGetQuarryId(ZNetView view, out ZDOID id)
        {
            id = ZDOID.None;
            if (Plugin.Instance == null || view == null || !view.IsValid() || !view.IsOwner()) return false;
            id = view.GetZDO().GetZDOID(UlvEncounters.QuarryKey);
            return id != ZDOID.None;
        }

        private static Player ResolveQuarry(BaseAI hunter, ZDOID id)
        {
            if (ZNetScene.instance == null || ZoneSystem.instance == null ||
                ZoneSystem.instance.GetGlobalKey(GlobalKeys.PassiveMobs)) return null;

            var instance = ZNetScene.instance.FindInstance(id);
            var player = instance != null ? instance.GetComponent<Player>() : null;
            if (player == null || player.IsDead() || player.IsTeleporting() || player.InIntro() ||
                player.InGhostMode() || player.InDebugFlyMode() || !VampireNetwork.IsVampire(player) ||
                VampireNetwork.IsInvisible(player) || !hunter.IsEnemy(player)) return null;

            return player;
        }
    }
}
