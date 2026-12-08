using System;
using System.Collections.Generic;
using HarmonyLib;
using Vampirizm.Building;
using Vampirizm.Networking;

namespace Vampirizm.Patches
{
    [HarmonyPatch]
    internal static class VampireComfortPatches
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
            bool isVampire = player != null && VampireNetwork.IsVampire(player);

            // Filter before vanilla sorts and selects one piece per comfort group.
            // This preserves the comfort of ordinary pieces in the same groups.
            for (int i = __result.Count - 1; i >= 0; i--)
            {
                Piece piece = __result[i];
                if (piece == null) continue;
                bool unavailableHeart = piece.TryGetComponent(out HeartOfDarkness heart) && (!isVampire || !heart.IsPlaced);
                bool unavailableCoffin = !isVampire && piece.GetComponent<CoffinBed>() != null;
                bool unavailableBath = !isVampire && piece.m_name == BloodBath.PieceName;
                if (unavailableHeart || unavailableCoffin || unavailableBath)
                    __result.RemoveAt(i);
            }
        }
    }
}
