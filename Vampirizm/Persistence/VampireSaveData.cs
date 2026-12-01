#nullable disable
using System;
using Newtonsoft.Json;
using System.Collections.Generic;
using System.Globalization;
using Vampirizm.Core;

namespace Vampirizm.Persistence
{
    public enum SaveReadResult { Missing, Loaded, Migrated, Invalid, UnsupportedVersion }

    public static class VampireSaveData
    {
        public const string Key = "com.igentuman.vampirizm.state";
        public const int CurrentVersion = 2;

        // Prefix retains forward-version protection. Numeric earned bonuses are never rebuilt from recipes.
        public static string Serialize(VampireState state) => "2|" + JsonConvert.SerializeObject(new Payload
        { Vampire = state.IsVampire, Blood = state.Blood, Progression = state.Sacrifices, Essences = state.Essences.Save() });

        private sealed class Payload
        {
            [JsonProperty(Required = Required.Always)] public bool Vampire { get; set; }
            [JsonProperty(Required = Required.Always)] public float Blood { get; set; }
            [JsonProperty(Required = Required.Always)] public SacrificeProgression Progression { get; set; }
            public Dictionary<string, int> Essences { get; set; }
        }

        public static SaveReadResult Read(IDictionary<string, string> data, out VampireState state)
        {
            state = new VampireState();
            if (!data.TryGetValue(Key, out var raw)) return SaveReadResult.Missing;
            if (string.IsNullOrEmpty(raw)) return SaveReadResult.Invalid;
            string[] parts = raw.Split(new[] { '|' }, 2);
            if (!int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out int version))
                return SaveReadResult.Invalid;
            if (version > CurrentVersion) return SaveReadResult.UnsupportedVersion;
            if (version == 2)
            {
                try
                {
                    if (parts.Length != 2 || raw.Length > 16 * 1024 * 1024) return SaveReadResult.Invalid;
                    var payload = JsonConvert.DeserializeObject<Payload>(parts[1], new JsonSerializerSettings { MaxDepth = 32 });
                    if (payload == null || !BloodRules.IsFinite(payload.Blood) || payload.Progression == null || !payload.Progression.Validate()) return SaveReadResult.Invalid;
                    state = new VampireState(payload.Vampire, payload.Blood)
                    {
                        Sacrifices = payload.Progression,
                        Essences = BloodEssenceProgression.Read(payload.Essences)
                    };
                    return SaveReadResult.Loaded;
                }
                catch (Exception ex) when (ex is JsonException || ex is ArgumentException || ex is OverflowException) { return SaveReadResult.Invalid; }
            }
            if (version != 0 && version != 1) return SaveReadResult.Invalid;
            parts = raw.Split('|');
            // Reserved legacy prototype format: 0|True/False|blood.
            if (parts.Length != 3) return SaveReadResult.Invalid;
            bool vampire;
            if (version == 0)
            {
                if (!bool.TryParse(parts[1], out vampire)) return SaveReadResult.Invalid;
            }
            else
            {
                if (parts[1] != "0" && parts[1] != "1") return SaveReadResult.Invalid;
                vampire = parts[1] == "1";
            }
            if (!float.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out float blood) ||
                !BloodRules.IsFinite(blood)) return SaveReadResult.Invalid;
            state = new VampireState(vampire, blood);
            return SaveReadResult.Migrated;
        }
    }
}
