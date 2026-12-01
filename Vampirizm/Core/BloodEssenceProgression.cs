using System;
using System.Collections.Generic;

namespace Vampirizm.Core
{
    internal enum BloodEssenceKind { Bear, Serpent, Ulv, Berserker, Asksvin, Moose }

    internal sealed class BloodEssenceProgression
    {
        internal const int Limit = 10;
        internal static readonly BloodEssenceKind[] Kinds = (BloodEssenceKind[])Enum.GetValues(typeof(BloodEssenceKind));

        private readonly int[] _counts = new int[Kinds.Length];

        internal int Count(BloodEssenceKind kind) => _counts[(int)kind];
        internal bool CanDrink(BloodEssenceKind kind) => Count(kind) < Limit;

        internal void RecordDrink(BloodEssenceKind kind)
        {
            if (CanDrink(kind)) _counts[(int)kind]++;
        }

        internal static int ClampCount(int count) => Math.Min(Limit, Math.Max(0, count));

        internal static float Bonus(int count, float perJar, bool rage) => count * perJar * (rage ? 1f : 0.5f);

        internal float Bonus(BloodEssenceKind kind, float perJar, bool rage) => Bonus(Count(kind), perJar, rage);
        internal float AttackDamage(bool rage) => (rage ? 0.5f : 1f) + Bonus(BloodEssenceKind.Bear, 0.05f, rage);
        internal float AttackSpeed(bool rage) => (rage ? 0.5f : 1f) + Bonus(BloodEssenceKind.Ulv, 0.05f, rage);

        internal static BloodEssenceProgression Read(Dictionary<string, int> saved)
        {
            var progression = new BloodEssenceProgression();
            if (saved == null) return progression;
            foreach (var kind in Kinds)
                if (saved.TryGetValue(kind.ToString(), out int count))
                    progression._counts[(int)kind] = ClampCount(count);
            return progression;
        }

        internal Dictionary<string, int> Save()
        {
            var saved = new Dictionary<string, int>();
            foreach (var kind in Kinds)
                if (Count(kind) > 0) saved.Add(kind.ToString(), Count(kind));
            return saved;
        }
    }
}
