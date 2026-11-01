using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace Vampirizm.Building
{
    internal static class BloodAltarAccess
    {
        private static readonly Func<PrivateArea, bool> Enabled = AccessTools.MethodDelegate<Func<PrivateArea, bool>>(AccessTools.Method(typeof(PrivateArea), "IsEnabled"));
        private static readonly Func<PrivateArea, Vector3, float, bool> Inside = AccessTools.MethodDelegate<Func<PrivateArea, Vector3, float, bool>>(AccessTools.Method(typeof(PrivateArea), "IsInside"));
        private static readonly Func<PrivateArea, long, bool> Permitted = AccessTools.MethodDelegate<Func<PrivateArea, long, bool>>(AccessTools.Method(typeof(PrivateArea), "IsPermitted"));
        private static readonly System.Reflection.FieldInfo Areas = AccessTools.Field(typeof(PrivateArea), "m_allAreas");
        internal static bool Check(Player player, Vector3 point)
        {
            if (player == null) return false;
            if (player == Player.m_localPlayer) return PrivateArea.CheckAccess(point, 0, false);
            bool denied = false;
            foreach (var area in (List<PrivateArea>)Areas.GetValue(null))
            {
                if (area == null || !Enabled(area) || !Inside(area, point, 0)) continue;
                if (area.GetComponent<Piece>()?.GetCreator() == player.GetPlayerID() || Permitted(area, player.GetPlayerID())) return true;
                denied = true;
            }
            return !denied;
        }
    }
}
