using HarmonyLib;
using UnityEngine;
using Vampirizm.Building;

namespace Vampirizm.Patches
{
    [HarmonyPatch(typeof(ItemStand), nameof(ItemStand.UseItem))]
    internal static class TrophyStandUsePatch
    {
        private static bool Prefix(ItemStand __instance, Humanoid user, ItemDrop.ItemData item, ref bool __result)
        {
            if (!__instance.TryGetComponent<TrophyStandVisual>(out _)) return true;

            __result = false;
            var view = __instance.GetComponent<ZNetView>();
            if (view == null || !view.IsValid()) return false;
            if (!PrivateArea.CheckAccess(__instance.transform.position))
            {
                user.Message(MessageHud.MessageType.Center, "$piece_noaccess");
                __result = true;
                return false;
            }
            if (__instance.HaveAttachment()) return false;
            if (item?.m_dropPrefab != null && item.m_shared.m_itemType == ItemDrop.ItemData.ItemType.Trophy)
                return true;

            user.Message(MessageHud.MessageType.Center, "$piece_itemstand_cantattach");
            __result = true;
            return false;
        }
    }

    [HarmonyPatch(typeof(ItemStand), "SetVisualItem")]
    internal static class TrophyStandVisualPatch
    {
        private static void Prefix(GameObject ___m_visualItem, out GameObject __state) => __state = ___m_visualItem;

        private static void Postfix(ItemStand __instance, int itemHash, GameObject ___m_visualItem,
            ItemDrop ___m_visualItemDrop, GameObject __state)
        {
            if (!__instance.TryGetComponent(out TrophyStandVisual visual)) return;
            if (itemHash == 0)
                visual.SetTrophy(null, __instance.m_attachOther, null);
            else if (!ReferenceEquals(___m_visualItem, __state))
                visual.SetTrophy(___m_visualItem, __instance.m_attachOther, ___m_visualItemDrop.m_itemData);
        }
    }
}
