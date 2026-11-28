using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using Vampirizm.Core;
using Vampirizm.Networking;

namespace Vampirizm.Combat
{
    internal static class FriendlyRegistry
    {
        private const string ProvocationKey = "com.igentuman.vampirizm.creature.provocation";
        private const double ProvocationSeconds = 60d;
        private const int ProvocationEntrySize = sizeof(long) + sizeof(double);

        private static ConfigEntry<string> _source;
        private static HashSet<string> _ids = new HashSet<string>();

        internal static void Initialize(ConfigEntry<string> source)
        {
            _source = source;
            _source.SettingChanged += (_, __) => Rebuild();
            Rebuild();
        }

        private static void Rebuild()
        {
            var errors = new List<string>();
            _ids = PrefabIdList.Parse(_source.Value, errors);
            if (errors.Count > 0) Plugin.Warn("Friendly creatures: ignored entries: " + string.Join(", ", errors));
        }

        internal static bool IsListed(Character creature)
            => creature != null && _ids.Count > 0 && _ids.Contains(Utils.GetPrefabName(creature.gameObject));

        internal static bool IsFriendlyTo(Character creature, Character target)
        {
            if (!(target is Player player) || creature == null || creature is Player) return false;
            string id = Utils.GetPrefabName(creature.gameObject);
            if (_ids.Contains(id)) return VampireNetwork.IsVampire(player);

            int minimum = MinimumLevel(id);
            return minimum > 0 && VampireNetwork.Level(player) >= minimum && !IsProvoked(creature, player);
        }

        internal static void Provoke(Character creature, Player attacker)
        {
            var net = ZNet.instance;
            if (net == null || !VampireNetwork.IsVampire(attacker)) return;
            string id = Utils.GetPrefabName(creature.gameObject);
            if (MinimumLevel(id) == 0 || _ids.Contains(id)) return;

            var view = creature.GetComponent<ZNetView>();
            if (view == null || !view.IsValid() || !view.IsOwner()) return;
            long attackerId = attacker.GetPlayerID();
            if (attackerId == 0) return;

            // Keep simultaneous attackers in one ZDO field so provocation follows AI ownership.
            ZDO zdo = view.GetZDO();
            byte[] previous = zdo.GetByteArray(ProvocationKey);
            double now = net.GetTimeSeconds();
            var next = new ZPackage();
            for (int offset = 0; previous != null && offset <= previous.Length - ProvocationEntrySize; offset += ProvocationEntrySize)
            {
                long playerId = BitConverter.ToInt64(previous, offset);
                double expires = BitConverter.ToDouble(previous, offset + sizeof(long));
                if (playerId == attackerId || expires <= now) continue;
                next.Write(playerId);
                next.Write(expires);
            }
            next.Write(attackerId);
            next.Write(now + ProvocationSeconds);
            zdo.Set(ProvocationKey, next.GetArray());
        }

        private static bool IsProvoked(Character creature, Player player)
        {
            var net = ZNet.instance;
            var view = creature.GetComponent<ZNetView>();
            if (net == null || view == null || !view.IsValid()) return false;
            byte[] entries = view.GetZDO().GetByteArray(ProvocationKey);
            if (entries == null) return false;

            long attackerId = player.GetPlayerID();
            double now = net.GetTimeSeconds();
            for (int offset = 0; offset <= entries.Length - ProvocationEntrySize; offset += ProvocationEntrySize)
            {
                if (BitConverter.ToInt64(entries, offset) == attackerId &&
                    BitConverter.ToDouble(entries, offset + sizeof(long)) > now) return true;
            }
            return false;
        }

        private static int MinimumLevel(string prefabId)
        {
            switch (prefabId)
            {
                case "Skeleton":
                case "Skeleton_NoArcher":
                case "Skeleton_Meadows":
                case "Skeleton_Meadows_noarcher":
                case "Skeleton_Mountains":
                case "Skeleton_Mountains_noarcher":
                case "Skeleton_Swamps":
                case "Skeleton_Swamps_noarcher":
                case "Skeleton_DeepNorth":
                case "Ghost":
                case "Ghost_sleeping":
                case "Blob":
                    return 50;
                case "Draugr":
                case "Draugr_sleeping":
                case "Draugr_Ranged":
                case "Draugr_Ranged_sleeping":
                case "Skeleton_Poison":
                    return 55;
                case "Draugr_Elite":
                case "Draugr_Elite_sleeping":
                case "BlobElite":
                    return 65;
                case "Wraith":
                    return 75;
                default:
                    return 0;
            }
        }
    }
}
