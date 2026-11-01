#nullable disable
using System;
using Newtonsoft.Json;
using Vampirizm.Configuration;
using Vampirizm.Core;

namespace Vampirizm.Building
{
    public enum SacrificeStage { Preparing, AwaitingGold, AwaitingBlood, RitualPlaying, RewardPending, Complete, Refunding }
    public sealed class BloodAltarState
    {
        public int Version { get; set; } = 1;
        public string RitualId { get; set; }
        public long WorldId { get; set; }
        public string AltarId { get; set; }
        public long Recipient { get; set; }
        public string RecipientName { get; set; }
        public string Trophy { get; set; }
        public string CountKey { get; set; }
        public int Count { get; set; }
        public string Currency { get; set; }
        public int GoldRequired { get; set; }
        public int GoldPaid { get; set; }
        public string Stat { get; set; }
        public float Reward { get; set; }
        public string ConfigurationRevision { get; set; }
        public SacrificeStage Stage { get; set; }
        public int Revision { get; set; }
        public string Operation { get; set; }
        public int Payment { get; set; }
        public string Victim { get; set; }
        public double StartedAt { get; set; }
        public AltarRitualConfig Ritual { get; set; }
        public bool Committed => Stage == SacrificeStage.RitualPlaying || Stage == SacrificeStage.RewardPending || Stage == SacrificeStage.Complete;
        public string Serialize() => JsonConvert.SerializeObject(this);
        public static BloodAltarState Read(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return null;
            if (raw.Length > 16384) throw new FormatException("Oversized offering record.");
            var s = JsonConvert.DeserializeObject<BloodAltarState>(raw);
            if (s == null || s.Version != 1 || !Guid.TryParseExact(s.RitualId, "N", out _) || s.Recipient == 0 ||
                string.IsNullOrEmpty(s.AltarId) || !BloodAltarConfigLoader.Id(s.Trophy) || !BloodAltarConfigLoader.Id(s.CountKey) ||
                !BloodAltarConfigLoader.Id(s.Currency) || s.Count < 1 || s.Count > 10 || s.GoldRequired < 1 || s.GoldPaid < 0 || s.GoldPaid > s.GoldRequired ||
                !SacrificeBonusRules.Stats.Contains(s.Stat ?? "") || !BloodRules.IsFinite(s.Reward) || s.Reward <= 0 || s.Reward > 100000 ||
                (s.Operation != null && !Guid.TryParseExact(s.Operation, "N", out _)) || !Enum.IsDefined(typeof(SacrificeStage), s.Stage) || s.Revision < 0 || s.Payment < 0 || s.Payment > s.GoldRequired || s.Ritual == null ||
                !BloodRules.IsFinite(s.Ritual.Duration) || s.Ritual.Duration <= 0 || s.Ritual.Duration > 120 || !BloodRules.IsFinite(s.Ritual.ModelLiftM) ||
                s.Ritual.ModelLiftM < 0 || s.Ritual.ModelLiftM > 2 || double.IsNaN(s.StartedAt) || double.IsInfinity(s.StartedAt))
                throw new FormatException("Invalid offering record; preserved for recovery.");
            return s;
        }
    }
}
