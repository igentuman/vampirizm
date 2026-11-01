using System;

namespace Vampirizm.Abilities
{
    public static class BloodRagePresentationRules
    {
        public const float ActivationDuration = 1.25f;
        public const float ReleaseAt = 0.32f;

        public static float Release(float seconds) => Smooth((seconds - ReleaseAt) / 0.16f);

        public static float ActivationWeight(float seconds)
            => Smooth(seconds / 0.2f) * (1f - Smooth((seconds - 0.75f) / (ActivationDuration - 0.75f)));

        public static float WingStroke(int phase, float progress)
        {
            if (float.IsNaN(progress) || progress <= 0f || progress >= 1f) return 0f;
            float start = BloodRageCombatRules.HitWindowStart(phase);
            float end = phase == BloodRageCombatRules.Secondary
                ? BloodRageCombatRules.SecondaryRakeEnd : BloodRageCombatRules.HitWindowEnd(phase);
            float load = Smooth(progress / start);
            float strike = Smooth((progress - start) / (end - start));
            float recover = 1f - Smooth((progress - end) / (1f - end));
            return (-0.35f * load + 1.35f * strike) * recover;
        }

        public static float Accent(int phase, float progress)
        {
            if (float.IsNaN(progress) || progress <= 0f || progress >= 1f) return 0f;
            float start = BloodRageCombatRules.HitWindowStart(phase);
            float end = BloodRageCombatRules.HitWindowEnd(phase);
            return Smooth((progress - start) / 0.06f) * (1f - Smooth((progress - end) / Math.Min(0.18f, 1f - end)));
        }

        private static float Smooth(float x)
        {
            x = Math.Max(0f, Math.Min(1f, x));
            return x * x * (3f - 2f * x);
        }
    }
}
