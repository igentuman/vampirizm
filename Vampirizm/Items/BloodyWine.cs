using Jotunn.Configs;
using Jotunn.Entities;
using Jotunn.Managers;
using UnityEngine;
using Vampirizm.Effects;

namespace Vampirizm.Items
{
    internal static class BloodyWine
    {
        internal const string PrefabName = "VampirizmBloodyWine";

        internal static bool IsWine(ItemDrop.ItemData item)
            => item?.m_dropPrefab != null && item.m_dropPrefab.name == PrefabName;

        internal static void Register() => PrefabManager.OnVanillaPrefabsAvailable += AddItem;

        private static void AddItem()
        {
            PrefabManager.OnVanillaPrefabsAvailable -= AddItem;
            Sprite icon = ItemVisuals.LoadIcon("bloody_wine");
            var effect = ScriptableObject.CreateInstance<BloodyWineEffect>();
            effect.name = BloodyWineEffect.EffectName;
            effect.m_name = "$item_vampirizm_bloody_wine";
            effect.m_tooltip = "$vampirizm_se_bloody_wine_tooltip";
            effect.m_ttl = BloodyWineEffect.Duration;
            effect.m_icon = icon;
            ItemManager.Instance.AddStatusEffect(new CustomStatusEffect(effect, false));

            var config = new ItemConfig
            {
                Name = "$item_vampirizm_bloody_wine",
                Description = "$item_vampirizm_bloody_wine_description",
                CraftingStation = "piece_MeadCauldron",
                MinStationLevel = 1,
                Amount = 1,
                Weight = 1f,
                StackSize = 20,
                Icons = new[] { icon },
                Requirements = new[]
                {
                    new RequirementConfig("Sap", 1),
                    new RequirementConfig("GiantBloodSack", 1),
                    new RequirementConfig("ProustitePowder", 1)
                }
            };
            var item = new CustomItem(PrefabName, "MeadHealthMinor", config);
            ItemDrop.ItemData.SharedData shared = item.ItemDrop.m_itemData.m_shared;
            shared.m_itemType = ItemDrop.ItemData.ItemType.Consumable;
            shared.m_food = shared.m_foodStamina = shared.m_foodEitr = shared.m_foodRegen = 0f;
            shared.m_consumeStatusEffect = effect;
            ItemManager.Instance.AddItem(item);
        }
    }
}
