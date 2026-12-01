using UnityEngine;
using Vampirizm.Core;
using Vampirizm.Feeding;

namespace Vampirizm.Effects
{
    internal static class SlimeProtection
    {
        internal const string EffectName = "VampirizmSlime";
        internal static readonly int EffectHash = EffectName.GetStableHashCode();
        private static StatusEffect _template;

        internal static float GetDuration(ItemDrop.ItemData item)
        {
            string id = BloodItemRegistry.PrefabId(item);
            if (id == null || Plugin.Instance == null) return 0f;
            var settings = Plugin.Instance.Settings;
            float duration = Mathf.Max(600f, settings.SlimeDuration.Value);
            if (id == "Guck") return duration * 0.5f;
            return id == settings.SlimeItem.Value.Trim() ? duration : 0f;
        }

        internal static bool IsActive(Player player) => player.GetSEMan().HaveStatusEffect(EffectHash);

        internal static bool IsWet(Player player) => player.GetSEMan().HaveStatusEffect(SEMan.s_statusEffectWet);

        internal static bool TryApply(Player player, Inventory inventory, ItemDrop.ItemData item)
        {
            var controller = player.GetComponent<VampireController>();
            float duration = GetDuration(item);
            if (controller == null || !controller.IsActiveVampire || duration <= 0f) return false;
            if (!controller.CanChange)
            {
                player.Message(MessageHud.MessageType.Center, "$vampirizm_unavailable");
                return true;
            }
            if (IsActive(player))
            {
                player.Message(MessageHud.MessageType.Center, "$vampirizm_slime_already_active");
                return true;
            }
            if (IsWet(player))
            {
                player.Message(MessageHud.MessageType.Center, "$vampirizm_slime_wet");
                return true;
            }
            if (!inventory.RemoveOneItem(item)) return true;
            StatusEffect template = Template();
            template.m_icon = item.GetIcon();
            template.m_ttl = duration;
            player.GetSEMan().AddStatusEffect(template);
            string emote = Plugin.Instance.Settings.SlimeEmote.Value.Trim();
            if (emote.Length == 0 || !player.StartEmote(emote)) player.GetZAnim().SetTrigger("eat");
            player.Message(MessageHud.MessageType.Center, "$vampirizm_slime_applied");
            return true;
        }

        internal static void Tick(Player player)
        {
            if (IsActive(player) && IsWet(player))
            {
                player.GetSEMan().RemoveStatusEffect(EffectHash, quiet: true);
                player.Message(MessageHud.MessageType.Center, "$vampirizm_slime_washed");
            }
        }

        internal static void Remove(Player player) => player.GetSEMan().RemoveStatusEffect(EffectHash, quiet: true);

        private static StatusEffect Template()
        {
            if (_template == null)
            {
                _template = ScriptableObject.CreateInstance<StatusEffect>();
                _template.name = EffectName;
                _template.m_name = "$vampirizm_se_slime";
                _template.m_tooltip = "$vampirizm_se_slime_tooltip";
                _template.hideFlags = HideFlags.HideAndDontSave;
            }
            return _template;
        }
    }
}
