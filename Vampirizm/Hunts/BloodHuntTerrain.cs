using System.Collections.Generic;
using UnityEngine;

namespace Vampirizm.Hunts
{
    internal static class BloodHuntTerrain
    {
        internal const float Radius = 50f;
        internal const float MaximumWaterDepth = 2f;
        private const float MinimumRetreatDistance = 140f;

        internal static Vector3 Retreat(Vector3 spawn, Vector3 center)
        {
            Vector3 outward = spawn - center;
            float heading = Mathf.Atan2(outward.z, outward.x);
            float desiredDistance = Random.Range(MinimumRetreatDistance, 220f);
            Vector3 best = spawn;
            for (int i = 0; i < 13; i++)
            {
                float angle = heading + (i % 2 == 0 ? 1f : -1f) * ((i + 1) / 2) * 0.26f;
                Vector3 direction = Direction(angle);
                Vector3 point = spawn;
                for (float distance = 5f; distance <= desiredDistance; distance += 5f)
                {
                    if (!RetreatStep(point, spawn + direction * distance, out var next)) break;
                    point = next;
                }
                float reach = Utils.DistanceXZ(spawn, point);
                if (reach >= MinimumRetreatDistance) return point;
                if (reach > Utils.DistanceXZ(spawn, best)) best = point;
            }
            return best;
        }

        internal static bool RetreatStep(Vector3 from, Vector3 candidate, out Vector3 point)
        {
            point = candidate;
            point.y = TerrainHeight(candidate) + 0.35f;
            float distance = Utils.DistanceXZ(from, candidate);
            return point.y > ZoneSystem.instance.m_waterLevel + 0.5f &&
                Mathf.Abs(point.y - from.y) <= Mathf.Max(1f, distance * 0.8f) &&
                !ZoneSystem.instance.IsLava(point);
        }

        internal static bool FindCenter(HuntDefinition definition, out Vector3 center)
        {
            center = default;
            var zones = ZoneSystem.instance;
            if (WorldGenerator.instance == null || zones == null ||
                !zones.FindClosestLocation("StartTemple", Vector3.zero, out var start)) return false;

            var points = new List<Vector3>(definition.Count);
            for (int attempt = 0; attempt < 1600; attempt++)
            {
                Vector3 candidate;
                if (definition.MaxRadius == 0)
                {
                    float north = definition.Biome == Heightmap.Biome.DeepNorth ? 1f : -1f;
                    candidate = new Vector3(Random.Range(-9500f, 9500f), 0, north * Random.Range(4500f, 10000f));
                    if (candidate.sqrMagnitude > 10000f * 10000f) continue;
                }
                else
                {
                    float distance = Mathf.Sqrt(Random.Range(definition.MinRadius * definition.MinRadius,
                        (float)definition.MaxRadius * definition.MaxRadius));
                    candidate = start.m_position + Direction(Random.Range(0f, Mathf.PI * 2f)) * distance;
                }

                if (!SpawnSurface(definition, candidate, out candidate) ||
                    !SpawnPositions(definition, candidate, points)) continue;
                center = candidate;
                return true;
            }
            return false;
        }

        internal static bool SpawnPositions(HuntDefinition definition, Vector3 center, List<Vector3> positions)
        {
            positions.Clear();
            float angle = Random.Range(0f, 2f * Mathf.PI);
            for (int slot = 0; slot < definition.Count; slot++)
            {
                float heading = angle + slot * (2f * Mathf.PI / definition.Count);
                Vector3 point = default;
                bool found = false;
                for (int attempt = 0; attempt < 8; attempt++)
                {
                    var offset = Direction(heading + Random.Range(-0.2f, 0.2f));
                    var candidate = center + offset * Random.Range(definition.Sea ? 17f : 10f, 35f);
                    if (!SpawnSurface(definition, candidate, out point) ||
                        positions.Exists(other => Utils.DistanceXZ(other, point) < (definition.Sea ? 12f : 5f))) continue;
                    found = true;
                    break;
                }
                if (!found) return false;
                positions.Add(point);
            }
            return true;
        }

        private static bool SpawnSurface(HuntDefinition definition, Vector3 candidate, out Vector3 point)
        {
            point = candidate;
            var world = WorldGenerator.instance;
            if (world.GetBiome(candidate.x, candidate.z) != definition.Biome) return false;
            float ground = TerrainHeight(candidate);
            float water = ZoneSystem.instance.m_waterLevel;
            if (definition.Sea)
            {
                point.y = water - 0.5f;
                return ground <= water - 8f &&
                    TerrainHeight(candidate + Vector3.right * 5f) <= water - 6f &&
                    TerrainHeight(candidate + Vector3.forward * 5f) <= water - 6f;
            }

            point.y = ground + 0.35f;
            if (ground < water + 0.5f || ZoneSystem.instance.IsLava(point)) return false;
            return Mathf.Abs(TerrainHeight(candidate + Vector3.right * 2f) - ground) < 1.8f &&
                Mathf.Abs(TerrainHeight(candidate + Vector3.forward * 2f) - ground) < 1.8f;
        }

        private static float TerrainHeight(Vector3 point)
            => ZoneSystem.instance.GetGroundHeight(point, out float height) ? height : WorldGenerator.instance.GetHeight(point);

        internal static bool Ground(Vector3 point, out Vector3 surface, out float depth)
        {
            surface = point;
            depth = 0f;
            if (!ZoneSystem.instance.GetGroundHeight(point, out float ground)) return false;
            surface.y = ground;
            WaterVolume volume = null;
            float water = Mathf.Max(ZoneSystem.instance.m_waterLevel, Floating.GetWaterLevel(surface + Vector3.up * 0.1f, ref volume));
            depth = water - ground;
            return true;
        }

        internal static bool FleeSurface(Vector3 point, out Vector3 surface)
            => Ground(point, out surface, out float depth) && depth <= MaximumWaterDepth &&
                !ZoneSystem.instance.IsLava(surface);

        internal static Vector3 Direction(float angle) => new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
    }
}
