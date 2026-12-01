using HarmonyLib;
using Vampirizm.Core;
using Vampirizm.Items;

namespace Vampirizm.Patches
{
    [HarmonyPatch]
    internal static class BloodEssencePatches
    {
        [HarmonyPrefix, HarmonyPatch(typeof(Player), nameof(Player.CanConsumeItem))]
        private static bool CanConsume(Player __instance, ItemDrop.ItemData item, ref bool __result)
        {
            if (!BloodEssences.TryGetKind(item, out var kind)) return true;
            if (CanDrink(__instance, kind)) return true;
            __result = false;
            return false;
        }

        [HarmonyPrefix, HarmonyPatch(typeof(Player), nameof(Player.ConsumeItem))]
        private static bool Consume(Player __instance, Inventory inventory, ItemDrop.ItemData item,
            bool checkWorldLevel, ref bool __result)
        {
            if (!BloodEssences.TryGetKind(item, out var kind)) return true;
            inventory = inventory ?? __instance.GetInventory();
            __result = inventory != null && __instance.CanConsumeItem(item, checkWorldLevel) && inventory.RemoveOneItem(item);
            if (__result) RecordDrink(kind);
            return false;
        }

        [HarmonyPostfix, HarmonyPatch(typeof(ItemDrop), nameof(ItemDrop.Eat))]
        private static void AfterPlacedDrink(ItemDrop __instance, bool __result)
        {
            if (__result && BloodEssences.TryGetKind(__instance.m_itemData, out var kind)) RecordDrink(kind);
        }

        private static bool CanDrink(Player player, BloodEssenceKind kind)
        {
            if (player != Player.m_localPlayer) return false;
            var controller = VampireController.Local;
            if (controller?.IsActiveVampire != true)
            {
                player.Message(MessageHud.MessageType.Center, "$vampirizm_food_vampire_only");
                return false;
            }
            if (!controller.CanChange) return false;
            if (controller.State.Essences.CanDrink(kind)) return true;
            player.Message(MessageHud.MessageType.Center, "$vampirizm_essence_limit");
            return false;
        }

        private static void RecordDrink(BloodEssenceKind kind)
        {
            var controller = VampireController.Local;
            controller.State.Essences.RecordDrink(kind);
            controller.SaveState();
        }

        [HarmonyPostfix, HarmonyPatch(typeof(Humanoid), nameof(Humanoid.StartAttack))]
        private static void AfterStartAttack(Humanoid __instance, bool __result)
        {
            if (!__result || __instance != Player.m_localPlayer) return;
            float speed = NormalAttackSpeed();
            if (speed != 1f) __instance.GetZAnim().SetSpeed(speed);
        }

        [HarmonyPrefix, HarmonyPatch(typeof(CharacterAnimEvent), nameof(CharacterAnimEvent.Speed))]
        private static void BeforeAnimationSpeed(Character ___m_character, ref float speedScale)
        {
            if (___m_character == Player.m_localPlayer && ___m_character != null && ___m_character.InAttack())
                speedScale *= NormalAttackSpeed();
        }

        private static float NormalAttackSpeed()
        {
            var controller = VampireController.Local;
            return controller?.IsActiveVampire == true && !controller.BloodRage.Active
                ? controller.State.Essences.AttackSpeed(false) : 1f;
        }
    }
}
