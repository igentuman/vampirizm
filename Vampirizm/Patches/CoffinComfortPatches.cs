using System;
using System.Collections.Generic;
using HarmonyLib;
using Vampirizm.Building;
using Vampirizm.Networking;

namespace Vampirizm.Patches
{
    [HarmonyPatch]
    internal static class CoffinComfortPatches
    {
        [ThreadStatic] private static Player _comfortPlayer;

        [HarmonyPrefix, HarmonyPatch(typeof(SE_Rested), nameof(SE_Rested.CalculateComfortLevel), typeof(Player))]
        private static void BeforeCalculateComfort(Player player, out Player __state)
        {
            __state = _comfortPlayer;
            _comfortPlayer = player;
        }

        [HarmonyFinalizer, HarmonyPatch(typeof(SE_Rested), nameof(SE_Rested.CalculateComfortLevel), typeof(Player))]
        private static void AfterCalculateComfort(Player __state) => _comfortPlayer = __state;

        [HarmonyPostfix, HarmonyPatch(typeof(SE_Rested), "GetNearbyComfortPieces")]
        private static void AfterGetNearbyComfortPieces(List<Piece> __result)
        {
            // The position-only overload has no player argument; use the local viewer.
            Player player = _comfortPlayer != null ? _comfortPlayer : Player.m_localPlayer;
            if (player != null && VampireNetwork.IsVampire(player)) return;

            // Filter before vanilla sorts and selects one piece per comfort group.
            // Subtracting the coffin bonus afterwards would also hide ordinary beds.
            for (int i = __result.Count - 1; i >= 0; i--)
                if (__result[i] != null && __result[i].GetComponent<CoffinBed>() != null)
                    __result.RemoveAt(i);
        }
    }
}
