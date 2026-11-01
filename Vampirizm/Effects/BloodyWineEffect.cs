using System;
using Vampirizm.Core;

namespace Vampirizm.Effects
{
    public sealed class BloodyWineEffect : StatusEffect
    {
        internal const string EffectName = "VampirizmBloodyWineEffect";
        internal static readonly int EffectHash = EffectName.GetStableHashCode();
        internal const float Duration = 15f * 60f;
        internal const float EitrCapacity = 100f;

        internal static bool IsActive(Player player) => player.GetSEMan().HaveStatusEffect(EffectHash);

        public override void ModifySkillLevel(global::Skills.SkillType skill, ref float level)
        {
            if (skill == global::Skills.SkillType.Run) level += 20f;
            if (skill == global::Skills.SkillType.BloodMagic) level += 15f;
        }

        public override void UpdateStatusEffect(float dt)
        {
            float previousTime = m_time;
            base.UpdateStatusEffect(dt);
            if (!(m_character is Player player) || player != Player.m_localPlayer ||
                player.IsDead() || player.InIntro() || player.IsTeleporting()) return;

            int ticks = (int)Math.Min(m_time, Duration) - (int)Math.Min(previousTime, Duration);
            if (ticks <= 0) return;
            player.Heal(ticks);
            player.AddEitr(ticks);
            var controller = player.GetComponent<VampireController>();
            if (controller != null && controller.IsActiveVampire) controller.AddBlood(ticks);
        }
    }
}
