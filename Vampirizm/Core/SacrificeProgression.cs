#nullable disable
using System;
using System.Collections.Generic;
using Vampirizm.Building;

namespace Vampirizm.Core
{
    public sealed class SacrificeReceipt
    {
        public BloodAltarState Offering { get; set; }
        public bool TrophyConsumed { get; set; }
        public string TrophyItem { get; set; }
        public Dictionary<string, string> PaymentItems { get; set; } = new Dictionary<string, string>(StringComparer.Ordinal);
        public Dictionary<string, int> Payments { get; set; } = new Dictionary<string, int>(StringComparer.Ordinal);
        public int TrophiesReturned { get; set; }
        public int GoldReturned { get; set; }
        public string Outcome { get; set; }
        public int Paid { get { int n = 0; foreach (int value in Payments.Values) n = checked(n + value); return n; } }
    }
    public sealed class SacrificeProgression
    {
        public Dictionary<string, float> Bonuses { get; set; } = new Dictionary<string, float>(StringComparer.Ordinal);
        public Dictionary<string, int> Counts { get; set; } = new Dictionary<string, int>(StringComparer.Ordinal);
        public Dictionary<string, SacrificeReceipt> Receipts { get; set; } = new Dictionary<string, SacrificeReceipt>(StringComparer.Ordinal);
        public HashSet<string> RejectedOperations { get; set; } = new HashSet<string>(StringComparer.Ordinal);
        public string ActiveRitual { get; set; }
        public float Bonus(string stat) => Bonuses.TryGetValue(stat, out float n) ? n : 0;
        public int Completed(string key) => Counts.TryGetValue(key, out int n) ? n : 0;
        public bool Reserve(BloodAltarState offer)
        {
            if (ActiveRitual != null && ActiveRitual != offer.RitualId) return false;
            if (Receipts.TryGetValue(offer.RitualId, out var existing))
                return existing.Outcome == null && existing.Offering.AltarId == offer.AltarId && existing.Offering.WorldId == offer.WorldId;
            if (Completed(offer.CountKey) + offer.Count > 10) return false;
            Receipts.Add(offer.RitualId, new SacrificeReceipt { Offering = BloodAltarState.Read(offer.Serialize()) });
            ActiveRitual = offer.RitualId;
            return true;
        }
        public bool Grant(BloodAltarState offer)
        {
            if (!Receipts.TryGetValue(offer.RitualId, out var receipt)) return false;
            if (receipt.Outcome != null) return receipt.Outcome == "granted";
            var frozen = receipt.Offering;
            if (ActiveRitual != offer.RitualId || !offer.Committed || !receipt.TrophyConsumed || receipt.Paid != frozen.GoldRequired ||
                offer.Trophy != frozen.Trophy || offer.Count != frozen.Count || offer.Stat != frozen.Stat || offer.Reward != frozen.Reward ||
                Completed(frozen.CountKey) + frozen.Count > 10 || receipt.TrophiesReturned != 0 || receipt.GoldReturned != 0) return false;
            Bonuses[frozen.Stat] = Bonus(frozen.Stat) + frozen.Reward;
            Counts[frozen.CountKey] = Completed(frozen.CountKey) + frozen.Count;
            receipt.Outcome = "granted";
            return true;
        }
        public void Finish(string ritual)
        {
            if (Receipts.TryGetValue(ritual, out var r) && r.Outcome != null && ActiveRitual == ritual) ActiveRitual = null;
        }
        public bool Validate()
        {
            if (RejectedOperations == null || RejectedOperations.Count > 100000 || Bonuses == null || Counts == null || Receipts == null || Bonuses.Count > 27 || Counts.Count > 4096 || Receipts.Count > 100000) return false;
            foreach (string operation in RejectedOperations) if (!Guid.TryParseExact(operation, "N", out _)) return false;
            foreach (var b in Bonuses) if (!SacrificeBonusRules.Stats.Contains(b.Key) || !BloodRules.IsFinite(b.Value) || b.Value < 0 || b.Value > 10000000) return false;
            foreach (var c in Counts) if (!Configuration.BloodAltarConfigLoader.Id(c.Key) || c.Value < 0 || c.Value > 10) return false;
            foreach (var entry in Receipts)
            {
                var r = entry.Value;
                if (r?.Offering == null || r.PaymentItems == null || r.Payments == null || r.Payments.Count > 10000 || r.Offering.RitualId != entry.Key || (r.Outcome != null && r.Outcome != "granted" && r.Outcome != "refunded")) return false;
                try { BloodAltarState.Read(r.Offering.Serialize()); if (r.Paid > r.Offering.GoldRequired) return false; } catch { return false; }
                if (r.TrophyItem != null && r.TrophyItem.Length > 262144) return false;
                foreach (var item in r.PaymentItems) if (!r.Payments.ContainsKey(item.Key) || item.Value == null || item.Value.Length > 262144) return false;
                foreach (var p in r.Payments) if (!Guid.TryParseExact(p.Key, "N", out _) || p.Value < 1) return false;
                if (r.TrophiesReturned < 0 || r.TrophiesReturned > (r.TrophyConsumed ? r.Offering.Count : 0) || r.GoldReturned < 0 || r.GoldReturned > r.Paid) return false;
            }
            return ActiveRitual == null || (Receipts.ContainsKey(ActiveRitual));
        }
    }
}
