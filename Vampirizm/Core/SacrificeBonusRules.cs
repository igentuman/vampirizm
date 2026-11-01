#nullable disable
using System;
using System.Collections.Generic;

namespace Vampirizm.Core
{
    public static class SacrificeBonusRules
    {
        public static readonly string[] DamageTypes = { "blunt", "slash", "pierce", "fire", "frost", "lightning", "poison", "spirit" };
        public static readonly HashSet<string> Stats = CreateStats();
        private static HashSet<string> CreateStats()
        {
            var stats = new HashSet<string>(StringComparer.Ordinal) { "run_speed_percent", "jump_height_percent", "drain_damage_percent",
                "unarmed_damage_percent", "max_health_flat", "max_stamina_flat", "max_blood_flat", "max_eitr_flat", "eitr_regen_flat",
                "parry_bonus_percent", "swim_speed_percent" };
            foreach (string type in DamageTypes) { stats.Add("damage_" + type + "_percent"); stats.Add("resist_" + type + "_percent"); }
            return stats;
        }
        public static float Multiplier(float percent) => 1f + Math.Max(0f, percent) / 100f;
        public static float JumpMultiplier(float percent) => (float)Math.Sqrt(Multiplier(percent));
        public static float Resist(float before, float normal, float percent)
            => Math.Max(0f, normal - Math.Max(0f, before) * Math.Max(0f, percent) / 100f);
        public static int FitsCap(float earned, float perTrophy, float? cap)
        {
            if (!cap.HasValue) return int.MaxValue;
            return Math.Max(0, (int)Math.Min(int.MaxValue, Math.Floor((cap.Value - earned + 0.00001) / perTrophy)));
        }
    }
}
