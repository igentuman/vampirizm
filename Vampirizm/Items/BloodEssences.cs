using System.Collections.Generic;
using Jotunn.Entities;
using Jotunn.Managers;
using UnityEngine;
using Vampirizm.Core;

namespace Vampirizm.Items
{
    internal static class BloodEssences
    {
        private const string MeadPrefab = "MeadHealthMinor";
        private const string IconPrefix = "blood_essence_";
        private static readonly Color BloodTint = new Color(0.9f, 0.15f, 0.19f);

        private static readonly Dictionary<string, BloodEssenceKind> ItemKinds = new Dictionary<string, BloodEssenceKind>();

        internal static string PrefabName(BloodEssenceKind kind) => "VampirizmBloodEssence" + kind;

        internal static bool TryGetKind(ItemDrop.ItemData item, out BloodEssenceKind kind)
            => ItemKinds.TryGetValue(item?.m_shared?.m_name ?? string.Empty, out kind);

        internal static void Register() => PrefabManager.OnVanillaPrefabsAvailable += AddItems;

        private static void AddItems()
        {
            PrefabManager.OnVanillaPrefabsAvailable -= AddItems;
            foreach (var kind in BloodEssenceProgression.Kinds)
            {
                string iconName = IconPrefix + kind.ToString().ToLowerInvariant();
                Sprite icon = ItemVisuals.LoadIcon(iconName);
                if (icon == null) continue;

                var item = new CustomItem(PrefabName(kind), MeadPrefab);
                ItemDrop.ItemData.SharedData shared = item.ItemDrop.m_itemData.m_shared;
                shared.m_name = "$item_vampirizm_" + iconName;
                shared.m_description = "$item_vampirizm_" + iconName + "_description";
                shared.m_icons = new[] { icon };
                shared.m_itemType = ItemDrop.ItemData.ItemType.Consumable;
                shared.m_consumeStatusEffect = null;
                shared.m_food = shared.m_foodStamina = shared.m_foodEitr = 0f;
                shared.m_maxStackSize = 50;
                shared.m_weight = 0.1f;

                ItemVisuals.Tint(item.ItemPrefab, BloodTint);
                ItemManager.Instance.AddItem(item);
                ItemKinds.Add(shared.m_name, kind);
            }
        }
    }
}
