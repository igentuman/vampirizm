#nullable disable
using System.Collections.Generic;

namespace Vampirizm.Configuration
{
    public sealed class BloodAltarConfig
    {
        public int Version { get; set; }
        public bool Enabled { get; set; }
        public string CurrencyPrefab { get; set; }
        public float InteractionDistanceM { get; set; }
        public bool Repeatable { get; set; }
        public int MaxTrophiesPerBatch { get; set; }
        public bool ExcludeBossTrophies { get; set; }
        public ParticipationConfig Participation { get; set; }
        public BloodSacrificeConfig BloodSacrifice { get; set; }
        public ProgressionConfig Progression { get; set; }
        public OfferingPersistenceConfig Persistence { get; set; }
        public List<string> ExcludedTrophies { get; set; }
        public AltarRitualConfig Ritual { get; set; }
        public Dictionary<string, SacrificeRecipe> Recipes { get; set; }
    }
    public sealed class ParticipationConfig
    {
        public string Payer { get; set; }
        public string Killer { get; set; }
        public string Recipient { get; set; }
    }
    public sealed class BloodSacrificeConfig
    {
        public float RadiusM { get; set; }
        public int KillsPerBatch { get; set; }
        public string Eligibility { get; set; }
        public bool AllowTamed { get; set; }
    }
    public sealed class ProgressionConfig
    {
        public int MaxTrophiesPerType { get; set; }
        public bool RetainOnDeath { get; set; }
        public bool RetainOnWorldChange { get; set; }
        public bool RetainOnCure { get; set; }
        public bool ActiveOnlyWhileVampire { get; set; }
        public Dictionary<string, float?> Caps { get; set; }
    }
    public sealed class OfferingPersistenceConfig
    {
        public bool PreserveUnfinishedOnWorldSave { get; set; }
        public bool ResumeUnfinishedOnWorldLoad { get; set; }
    }
    public sealed class AltarRitualConfig
    {
        public float ChargeSeconds { get; set; }
        public float LiftSeconds { get; set; }
        public float ConvergeSeconds { get; set; }
        public float SettleSeconds { get; set; }
        public float ModelLiftM { get; set; }
        [YamlDotNet.Serialization.YamlIgnore] public float StrikeAt => ChargeSeconds + LiftSeconds + ConvergeSeconds;
        [YamlDotNet.Serialization.YamlIgnore] public float Duration => StrikeAt + SettleSeconds;
    }
    public sealed class SacrificeRecipe
    {
        public string CountKey { get; set; }
        public int GoldPerTrophy { get; set; }
        public SacrificeReward Reward { get; set; }
    }
    public sealed class SacrificeReward
    {
        public string Stat { get; set; }
        public float PerTrophy { get; set; }
    }
}
