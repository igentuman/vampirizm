using System.Collections.Generic;
using Newtonsoft.Json;
using UnityEngine;
using Vampirizm.Core;
using Vampirizm.Items;

namespace Vampirizm.Hunts
{
    internal sealed class HuntDefinition
    {
        internal static int ActivationCost(int type) => 50 + 5 * type;

        internal static readonly HuntDefinition[] All =
        {
            new HuntDefinition("bear", "Bjorn", BloodEssenceKind.Bear, "TrophyBjorn", 5, 15, Heightmap.Biome.BlackForest, 0, 1000),
            new HuntDefinition("serpent", "Serpent", BloodEssenceKind.Serpent, "TrophySerpent", 3, 20, Heightmap.Biome.Ocean, 0, 2000),
            new HuntDefinition("ulv", "Ulv", BloodEssenceKind.Ulv, "TrophyUlv", 10, 15, Heightmap.Biome.Mountain, 0, 4000),
            new HuntDefinition("berserker", "GoblinBrute", BloodEssenceKind.Berserker, "TrophyGoblinBrute", 5, 15, Heightmap.Biome.Plains, 3000, 7000),
            new HuntDefinition("asksvin", "Asksvin", BloodEssenceKind.Asksvin, "TrophyAsksvin", 7, 20, Heightmap.Biome.AshLands, 0, 0),
            new HuntDefinition("moose", "Moose", BloodEssenceKind.Moose, "TrophyMoose", 7, 20, Heightmap.Biome.DeepNorth, 0, 0)
        };

        internal readonly string Key, Prefab, Essence, Trophy;
        internal readonly int Count, Seconds, MinRadius, MaxRadius;
        internal readonly Heightmap.Biome Biome;
        internal bool Sea => Biome == Heightmap.Biome.Ocean;

        private HuntDefinition(string key, string prefab, BloodEssenceKind essence, string trophy, int count,
            int minutes, Heightmap.Biome biome, int minRadius, int maxRadius)
        {
            Key = key;
            Prefab = prefab;
            Essence = BloodEssences.PrefabName(essence);
            Trophy = trophy;
            Count = count;
            Seconds = minutes * 60;
            Biome = biome;
            MinRadius = minRadius;
            MaxRadius = maxRadius;
        }
    }

    internal enum HuntPhase { Assigned, Active, Finished }

    internal sealed class HuntSnapshot
    {
        public string Id;
        public long World;
        public int Type;
        public HuntPhase Phase;
        public float X, Y, Z, Remaining;
        public int Kills;
        // Hunts already active or finished at upgrade time awarded essence as drops.
        public bool EssenceOnClaim;

        [JsonIgnore] internal Vector3 Center
        {
            get => new Vector3(X, Y, Z);
            set { X = value.x; Y = value.y; Z = value.z; }
        }

        [JsonIgnore] internal HuntDefinition Definition => HuntDefinition.All[Type];
        [JsonIgnore] internal int EssenceReward => EssenceOnClaim ? Mathf.Clamp(Kills, 0, Definition.Count) : 0;
    }

    internal sealed class HuntRound
    {
        public long Hunter;
        public HuntSnapshot State;
        public List<HuntTarget> Targets = new List<HuntTarget>();
        public List<HuntTrailPoint> DeferredTrail = new List<HuntTrailPoint>();
        public bool Claimed;
        // Existing assignments keep their reservation when loaded from a ledger without this field.
        public bool AwaitingPayment;

        [JsonIgnore] internal float NextSpawnAt;
    }

    internal struct HuntTrailPoint
    {
        public float X, Z;

        internal HuntTrailPoint(Vector3 position)
        {
            X = position.x;
            Z = position.z;
        }
    }

    internal sealed class HuntTarget
    {
        public bool Killed;
        // The game assigns a new ZDOID on each world load.
        internal ZDOID Id;
    }

    internal sealed class HuntProfile
    {
        public HuntSnapshot Current;
        public string PaidAttempt;
        public int Unlocked;
        public int EssenceDelivered;
        public Dictionary<int, HuntResult> Results = new Dictionary<int, HuntResult>();
        public Dictionary<long, string> Receipts = new Dictionary<long, string>();

        internal HuntResult GetResult(int type)
        {
            Results.TryGetValue(type, out var saved);
            if (Current?.Phase != HuntPhase.Finished || Current.Type != type) return saved;
            return new HuntResult
            {
                Best = Mathf.Max(Current.Kills, saved?.Best ?? 0),
                Last = Current.Kills,
                Attempts = (saved?.Attempts ?? 0) + 1
            };
        }

        internal void ConfirmResult()
        {
            var hunt = Current;
            Results[hunt.Type] = GetResult(hunt.Type);
            Unlocked = Mathf.Min(HuntDefinition.All.Length - 1, Mathf.Max(Unlocked, hunt.Type + 1));
            Receipts[hunt.World] = hunt.Id;
            PaidAttempt = null;
            EssenceDelivered = 0;
            Current = null;
        }
    }

    internal sealed class HuntResult
    {
        public int Best, Last, Attempts;
    }
}
