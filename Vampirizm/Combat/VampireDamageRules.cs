using Vampirizm.Core;

namespace Vampirizm.Combat
{
    public enum SpiritRule
    {
        WholeHit,
        SpiritOnly
    }

    public readonly struct DamageScale
    {
        public readonly float Whole;
        public readonly float Spirit;

        public DamageScale(float whole, float spirit)
        {
            Whole = whole;
            Spirit = spirit;
        }

        public bool IsIdentity => Whole == 1f && Spirit == 1f;
    }

    public static class VampireDamageRules
    {
        public static DamageScale Scale(bool silver, bool hasSpirit, SpiritRule rule, float multiplier)
        {
            float factor = BloodRules.IsFinite(multiplier) ? System.Math.Max(1f, System.Math.Min(multiplier, 100f)) : 1f;
            if (silver || (hasSpirit && rule == SpiritRule.WholeHit)) return new DamageScale(factor, 1f);
            if (hasSpirit) return new DamageScale(1f, factor);
            return new DamageScale(1f, 1f);
        }

        public static float UnarmedMultiplier(float level, float maxMultiplier)
        {
            float max = BloodRules.IsFinite(maxMultiplier) ? System.Math.Max(1f, System.Math.Min(maxMultiplier, 100f)) : 1f;
            return 1f + (max - 1f) * BloodRules.Clamp(level, 100f) / 100f;
        }

        private static float AbilityMultiplier(float level, float maximum)
            => 1f + (maximum - 1f) * System.Math.Max(0f, BloodRules.Clamp(level, 100f) - 1f) / 99f;

        public static float OrbMultiplier(float bloodMagicLevel) => AbilityMultiplier(bloodMagicLevel, 5f);

        public static float BloodRageMultiplier(float vampirismLevel, float bloodMagicLevel)
            => AbilityMultiplier(vampirismLevel, 3f) * AbilityMultiplier(bloodMagicLevel, 3f);

        public static float DrainMultiplier(float vampirismLevel, float bloodMagicLevel)
            => AbilityMultiplier(vampirismLevel, 5f) * AbilityMultiplier(bloodMagicLevel, 2f);
    }
}
