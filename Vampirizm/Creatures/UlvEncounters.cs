using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using Vampirizm.Networking;

namespace Vampirizm.Creatures
{
    internal sealed class UlvEncounters
    {
        internal static readonly KeyValuePair<int, int> QuarryKey = ZDO.GetHashZDOID("com.igentuman.vampirizm.ulv.quarry");
        private const string TimerKey = "com.igentuman.vampirizm.ulv.remaining";
        private const float RollInterval = 20f * 60f;
        private const float RollChance = 0.05f;
        private const float MinDistance = 20f;
        private const float MaxDistance = 35f;
        private const float GroupRadius = 6f;
        private const int SpawnAttempts = 20;
        private float _remaining = RollInterval;

        internal void Load(Dictionary<string, string> data)
        {
            _remaining = RollInterval;
            if (data.TryGetValue(TimerKey, out string raw) &&
                float.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out float remaining) &&
                remaining > 0f && remaining <= RollInterval)
                _remaining = remaining;
        }

        internal void Save(Dictionary<string, string> data)
            => data[TimerKey] = _remaining.ToString("R", CultureInfo.InvariantCulture);

        internal void Update(Player vampire, float dt)
        {
            if (vampire.IsDead() || vampire.InIntro() || vampire.IsTeleporting()) return;
            _remaining -= dt;
            if (_remaining > 0f) return;

            _remaining += RollInterval;
            if (Random.value >= RollChance || SpawnSystem.m_nospawn || vampire.InInterior()) return;

            var zone = ZoneSystem.instance;
            var scene = ZNetScene.instance;
            if (zone == null || scene == null) return;
            var prefab = scene.GetPrefab("Ulv");
            if (prefab != null) SpawnPack(vampire, zone, prefab);
        }

        private static void SpawnPack(Player vampire, ZoneSystem zone, GameObject prefab)
        {
            Vector3 origin = vampire.transform.position;
            int count = Random.Range(1, 4);
            var positions = new List<Vector3>(count);
            for (int attempt = 0; attempt < SpawnAttempts && positions.Count < count; attempt++)
            {
                Vector2 offset = Random.insideUnitCircle * (positions.Count == 0 ? MaxDistance : GroupRadius);
                Vector3 center = positions.Count == 0 ? origin : positions[0];
                Vector3 point = center + new Vector3(offset.x, 0f, offset.y);
                if (!IsSpawnPoint(origin, zone, ref point) || positions.Exists(other => (other - point).sqrMagnitude < 4f))
                    continue;

                positions.Add(point);
            }

            ZDOID quarry = vampire.GetZDOID();
            foreach (Vector3 point in positions)
            {
                GameObject ulv = Object.Instantiate(prefab, point + Vector3.up * 0.1f, Quaternion.identity);
                var view = ulv.GetComponent<ZNetView>();
                if (view != null && view.IsValid() && view.IsOwner()) view.GetZDO().Set(QuarryKey, quarry);
            }
        }

        private static bool IsSpawnPoint(Vector3 origin, ZoneSystem zone, ref Vector3 point)
        {
            zone.GetGroundData(ref point, out Vector3 normal, out _, out _, out Heightmap ground);
            float distance = (point - origin).sqrMagnitude;
            if (ground == null || normal.y < 0.7f || distance < MinDistance * MinDistance || distance > MaxDistance * MaxDistance ||
                Mathf.Abs(point.y - origin.y) > 10f || point.y <= ZoneSystem.c_WaterLevel ||
                ground.IsLava(point) || point.y <= Floating.GetLiquidLevel(point) || zone.IsBlocked(point))
                return false;

            foreach (Player player in Player.GetAllPlayers())
            {
                if (player == null || player.IsDead()) continue;
                float separation = (player.transform.position - point).sqrMagnitude;
                if (separation < 12f * 12f || (separation < MaxDistance * MaxDistance && !VampireNetwork.IsVampire(player)))
                    return false;
            }
            return true;
        }
    }
}
