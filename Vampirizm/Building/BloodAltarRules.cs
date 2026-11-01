#nullable disable
using System;
using Vampirizm.Configuration;
using Vampirizm.Core;

namespace Vampirizm.Building
{
    public static class BloodAltarRules
    {
        public static bool MatchesRequest(BloodAltarState state, string ritual, int revision)
            => revision == (state?.Revision ?? -1) && string.Equals(ritual, state?.RitualId ?? "", StringComparison.Ordinal);
        public static int Allowance(SacrificeProgression progress, BloodAltarConfig config, string trophy)
        {
            if (!config.Enabled || !config.Recipes.TryGetValue(trophy, out var recipe) || config.ExcludedTrophies.Contains(trophy)) return 0;
            string key = recipe.CountKey ?? trophy;
            if (!config.Repeatable && progress.Completed(key) > 0) return 0;
            int count = Math.Min(config.MaxTrophiesPerBatch, config.Progression.MaxTrophiesPerType - progress.Completed(key));
            config.Progression.Caps.TryGetValue(recipe.Reward.Stat, out var cap);
            return Math.Max(0, Math.Min(count, SacrificeBonusRules.FitsCap(progress.Bonus(recipe.Reward.Stat), recipe.Reward.PerTrophy, cap)));
        }
        public static bool CanOffer(SacrificeProgression progress, BloodAltarConfig config, string trophy, int count)
            => progress.ActiveRitual == null && count >= 1 && count <= Allowance(progress, config, trophy);
        public static int Payment(int stack, int paid, int required) => Math.Max(0, Math.Min(stack, required - paid));
        public static bool CanSacrifice(BloodAltarState s, long killer, float distanceSquared, float radius)
            => s != null && s.Stage == SacrificeStage.AwaitingBlood && s.GoldPaid == s.GoldRequired && s.Recipient == killer &&
                BloodRules.IsFinite(distanceSquared) && distanceSquared >= 0 && distanceSquared <= radius * radius;
    }
}
