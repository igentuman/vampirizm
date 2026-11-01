#nullable disable
using System;
using System.IO;
using System.Text;
using Vampirizm.Core;
using YamlDotNet.Serialization;
using YamlDotNet.Serialization.NamingConventions;

namespace Vampirizm.Configuration
{
    public static class BloodAltarConfigLoader
    {
        public const int MaxYamlBytes = 256 * 1024;
        public static string DefaultYaml
        {
            get
            {
                using var stream = typeof(BloodAltarConfigLoader).Assembly.GetManifestResourceStream("Vampirizm.Configuration.blood_altar.defaults.yaml");
                if (stream == null) throw new InvalidOperationException("Missing embedded blood altar configuration.");
                using var reader = new StreamReader(stream);
                return reader.ReadToEnd();
            }
        }
        public static BloodAltarConfig Parse(string yaml)
        {
            Require(!string.IsNullOrWhiteSpace(yaml) && Encoding.UTF8.GetByteCount(yaml) <= MaxYamlBytes, "Empty or oversized YAML.");
            var config = new DeserializerBuilder().WithNamingConvention(UnderscoredNamingConvention.Instance)
                .WithDuplicateKeyChecking().Build().Deserialize<BloodAltarConfig>(yaml);
            Validate(config);
            return config;
        }
        public static string Serialize(BloodAltarConfig config) => new SerializerBuilder()
            .WithNamingConvention(UnderscoredNamingConvention.Instance).IgnoreFields().Build().Serialize(config);
        public static void Validate(BloodAltarConfig c)
        {
            Require(c != null && c.Version == 1, "Unsupported altar schema.");
            Require(Id(c.CurrencyPrefab) && Range(c.InteractionDistanceM, .5f, 10f), "Invalid currency/distance.");
            Require(c.MaxTrophiesPerBatch >= 1 && c.MaxTrophiesPerBatch <= 10 && c.ExcludeBossTrophies, "Invalid batch or boss policy.");
            Require(c.Participation != null && c.Participation.Payer == "initiator" && c.Participation.Killer == "initiator" && c.Participation.Recipient == "initiator", "Only initiator participation is supported.");
            Require(c.BloodSacrifice != null && Range(c.BloodSacrifice.RadiusM, .1f, 20f) && c.BloodSacrifice.KillsPerBatch == 1 && c.BloodSacrifice.Eligibility == "feeding_donors" && !c.BloodSacrifice.AllowTamed, "Invalid donor policy.");
            Require(c.Progression != null && c.Progression.MaxTrophiesPerType == 10 && c.Progression.RetainOnDeath && c.Progression.RetainOnWorldChange && c.Progression.RetainOnCure && c.Progression.ActiveOnlyWhileVampire, "Progression must persist with a lifetime ten-per-type limit.");
            Require(c.Progression.Caps != null, "Missing caps.");
            foreach (var cap in c.Progression.Caps) Require(SacrificeBonusRules.Stats.Contains(cap.Key) && (!cap.Value.HasValue || Range(cap.Value.Value, 0, 100000)), "Invalid cap: " + cap.Key);
            Require(c.Persistence != null && c.Persistence.PreserveUnfinishedOnWorldSave && c.Persistence.ResumeUnfinishedOnWorldLoad, "Offering persistence is required.");
            Require(c.ExcludedTrophies != null, "Missing excluded trophies.");
            foreach (string id in c.ExcludedTrophies) Require(Id(id), "Invalid excluded trophy.");
            Require(c.Ritual != null && Range(c.Ritual.ChargeSeconds, .1f, 30) && Range(c.Ritual.LiftSeconds, .1f, 30) && Range(c.Ritual.ConvergeSeconds, .1f, 30) && Range(c.Ritual.SettleSeconds, .1f, 30) && Range(c.Ritual.ModelLiftM, 0, 2), "Invalid ritual timing/lift.");
            Require(c.Recipes != null && c.Recipes.Count > 0 && c.Recipes.Count <= 2048, "Missing/oversized recipe catalogue.");
            foreach (var entry in c.Recipes)
            {
                var r = entry.Value;
                Require(Id(entry.Key) && r != null && (r.CountKey == null || Id(r.CountKey)), "Invalid recipe ID.");
                Require(!c.ExcludedTrophies.Contains(entry.Key) && r.GoldPerTrophy > 0 && r.GoldPerTrophy <= int.MaxValue / 10, "Excluded trophy or invalid price: " + entry.Key);
                Require(r.Reward != null && r.Reward.Stat != null && SacrificeBonusRules.Stats.Contains(r.Reward.Stat) && Range(r.Reward.PerTrophy, .000001f, 10000), "Invalid reward: " + entry.Key);
                Require(c.Progression.Caps.ContainsKey(r.Reward.Stat), "Each reward stat needs a cap (null permits unlimited): " + entry.Key);
            }
        }
        internal static bool Id(string value)
        {
            if (string.IsNullOrEmpty(value) || value.Length > 128) return false;
            foreach (char ch in value) if (!char.IsLetterOrDigit(ch) && ch != '_' && ch != '-') return false;
            return true;
        }
        private static bool Range(float n, float min, float max) => BloodRules.IsFinite(n) && n >= min && n <= max;
        private static void Require(bool valid, string message) { if (!valid) throw new InvalidDataException(message); }
    }
}
