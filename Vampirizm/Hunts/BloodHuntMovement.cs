using System.Collections.Generic;
using UnityEngine;

namespace Vampirizm.Hunts
{
    internal sealed class BloodHuntMovement : MonoBehaviour
    {
        internal const string RetreatKey = "vampirizm_hunt_retreat_goal";
        internal const string ArrivedKey = "vampirizm_hunt_retreat_arrived";
        internal const string VirtualKey = "vampirizm_hunt_retreat_virtual";
        internal const string AlignGroundKey = "vampirizm_hunt_retreat_align_ground";
        internal const float ArrivalDistance = 3f;
        private const string AttackerKey = "vampirizm_hunt_attacker";
        private const float CombatSeconds = 9f;

        private readonly List<Vector3> _path = new List<Vector3>();
        private readonly Queue<Vector3> _visited = new Queue<Vector3>();
        private int _corner;
        private Vector3 _destination, _trackPosition, _progressPosition;
        private float _nextRoute, _nextTrack, _progressAt, _combatUntil;
        private bool _hasTrackPosition, _hadOwner, _fighting, _returningToSea, _running;
        private ZDOID _lastAttacker;

        internal bool ReturningToSea => _returningToSea;

        internal void Retaliate(ZDO data, Player attacker)
        {
            _lastAttacker = attacker.GetZDOID();
            data.Set(AttackerKey, _lastAttacker);
            _combatUntil = Time.time + CombatSeconds;
            _path.Clear();
        }

        internal bool Fight(ZDO data, out Player attacker)
        {
            ZDOID attackerId = data.GetZDOID(AttackerKey);
            if (attackerId != _lastAttacker)
            {
                _lastAttacker = attackerId;
                _combatUntil = Time.time + CombatSeconds;
            }
            attacker = null;
            if (attackerId == ZDOID.None) return false;
            if (Time.time < _combatUntil)
            {
                attacker = ZNetScene.instance.FindInstance(attackerId)?.GetComponent<Player>();
                if (attacker != null && !attacker.IsDead() && !attacker.IsTeleporting() &&
                    Utils.DistanceXZ(transform.position, attacker.transform.position) < 40f)
                {
                    _fighting = true;
                    return true;
                }
            }
            data.Set(AttackerKey, ZDOID.None);
            _lastAttacker = ZDOID.None;
            return false;
        }

        internal bool EndFight()
        {
            if (!_fighting) return false;
            _fighting = false;
            _path.Clear();
            _nextRoute = 0f;
            return true;
        }

        internal bool ReturnToSea(ZDO data)
        {
            float distance = Utils.DistanceXZ(transform.position, data.GetVec3(BloodHuntServer.CenterKey, transform.position));
            bool returning = distance > (_returningToSea ? 32f : 85f);
            if (returning != _returningToSea)
            {
                _path.Clear();
                _nextRoute = 0f;
            }
            return _returningToSea = returning;
        }

        internal void Move(BaseAI ai, ZDO data, bool sea)
        {
            Vector3 position = transform.position;
            if (_corner < _path.Count)
            {
                if (Utils.DistanceXZ(position, _progressPosition) >= 1.5f)
                {
                    _progressPosition = position;
                    _progressAt = Time.time;
                }
                if (Time.time - _progressAt > 4f || (!sea && !BloodHuntTerrain.FleeSurface(_destination, out _)))
                    ForgetRoute(0.35f);
                else
                {
                    while (_corner < _path.Count && Utils.DistanceXZ(position, _path[_corner]) < 1.6f)
                        _corner++;
                    if (_corner < _path.Count)
                    {
                        Vector3 direction = _path[_corner] - position;
                        direction.y = 0;
                        if (sea || BloodHuntTerrain.FleeSurface(position + direction.normalized * Mathf.Min(2f, direction.magnitude), out _))
                        {
                            ai.MoveTowards(direction, run: _running);
                            return;
                        }
                        ForgetRoute(0.35f);
                    }
                    else ForgetRoute(_running ? 0f : Random.Range(1.5f, 4f));
                }
            }

            if (sea)
            {
                var home = data.GetVec3(BloodHuntServer.HomeKey, position);
                if (Time.time >= _nextRoute)
                {
                    _nextRoute = Time.time + 0.8f;
                    if (FindPath(ai, home, sea: true)) BeginRoute(home, run: true);
                }
                var direction = home - position;
                direction.y = 0f;
                ai.MoveTowards(direction, run: true);
                return;
            }

            ai.StopMoving();
            if (Time.time < _nextRoute) return;
            _nextRoute = Time.time + 0.8f;
            if (!data.GetVec3(RetreatKey, out var retreat)) return;
            float remaining = Utils.DistanceXZ(position, retreat);
            if (!data.GetBool(ArrivedKey) && remaining > ArrivalDistance)
            {
                FindRetreatRoute(ai, position, retreat, remaining);
                return;
            }
            if (!data.GetBool(ArrivedKey)) data.Set(ArrivedKey, true);

            for (int i = 0; i < 10; i++)
            {
                float angle = Random.Range(0f, Mathf.PI * 2f);
                var point = retreat + BloodHuntTerrain.Direction(angle) * Random.Range(6f, 19f);
                if (!BloodHuntTerrain.FleeSurface(point, out point) || Utils.DistanceXZ(point, position) < 5f ||
                    RecentlyVisited(point) || !FindPath(ai, point, sea: false)) continue;
                BeginRoute(point, run: false);
                return;
            }
        }

        private void FindRetreatRoute(BaseAI ai, Vector3 position, Vector3 retreat, float remaining)
        {
            Vector3 direction = retreat - position;
            float heading = Mathf.Atan2(direction.z, direction.x);
            // Shorter legs keep pathfinding on terrain that has streamed in.
            for (float length = 28f; length >= 4f; length -= 8f)
            {
                for (int i = 0; i < 5; i++)
                {
                    float angle = heading + (i % 2 == 0 ? 1f : -1f) * ((i + 1) / 2) * 0.5f;
                    var point = position + BloodHuntTerrain.Direction(angle) * Mathf.Min(length, remaining);
                    if (Utils.DistanceXZ(point, retreat) >= remaining || RecentlyVisited(point) ||
                        !BloodHuntTerrain.FleeSurface(point, out point) || !FindPath(ai, point, sea: false)) continue;
                    BeginRoute(point, run: true);
                    return;
                }
            }
        }

        private bool FindPath(BaseAI ai, Vector3 point, bool sea)
        {
            if (Pathfinding.instance == null ||
                !Pathfinding.instance.GetPath(transform.position, point, _path, ai.m_pathAgentType, requireFullPath: true) ||
                _path.Count < 2)
            {
                _path.Clear();
                return false;
            }
            if (sea) return true;
            Vector3 from = transform.position;
            foreach (var corner in _path)
            {
                int samples = Mathf.Max(1, Mathf.CeilToInt(Utils.DistanceXZ(from, corner) / 2f));
                for (int i = 1; i <= samples; i++)
                {
                    if (BloodHuntTerrain.FleeSurface(Vector3.Lerp(from, corner, (float)i / samples), out _)) continue;
                    _path.Clear();
                    return false;
                }
                from = corner;
            }
            return true;
        }

        private bool RecentlyVisited(Vector3 point)
        {
            foreach (var visited in _visited)
                if (Utils.DistanceXZ(visited, point) < 5f) return true;
            return false;
        }

        private void BeginRoute(Vector3 point, bool run)
        {
            _destination = point;
            _running = run;
            _corner = 1;
            _progressPosition = transform.position;
            _progressAt = Time.time;
        }

        private void ForgetRoute(float delay)
        {
            _path.Clear();
            _visited.Enqueue(_destination);
            if (_visited.Count > 4) _visited.Dequeue();
            _nextRoute = Time.time + delay;
        }

        internal void LeaveTrack(Character character, ZDO data)
        {
            if (Time.time < _nextTrack) return;
            _nextTrack = Time.time + 0.25f;
            Vector3 position = transform.position;
            if (!_hasTrackPosition)
            {
                _trackPosition = position;
                _hasTrackPosition = true;
                return;
            }
            if (Utils.DistanceXZ(position, _trackPosition) < 3f) return;
            if (!character.IsSwimming() && BloodHuntTerrain.Ground(position, out var surface, out float depth) &&
                depth < 0f && Mathf.Abs(position.y - surface.y) < 2f)
            {
                _trackPosition = position;
                BloodHuntNetwork.Track(data, surface);
            }
        }

        internal void CheckOwnership(bool owner)
        {
            if (_hadOwner == owner) return;
            _hadOwner = owner;
            _path.Clear();
            _visited.Clear();
            _hasTrackPosition = false;
            _fighting = false;
            _returningToSea = false;
            _lastAttacker = ZDOID.None;
        }

        internal bool UpdateVirtualTravel(BaseAI ai, ZDO data)
        {
            if (data.GetBool(VirtualKey))
            {
                _path.Clear();
                _nextRoute = 0f;
                _hasTrackPosition = false;
                ai.StopMoving();
                return true;
            }

            if (data.GetBool(AlignGroundKey) &&
                BloodHuntTerrain.Ground(data.GetPosition(), out var surface, out _))
            {
                var position = surface + Vector3.up * 0.35f;
                var body = GetComponent<Rigidbody>();
                if (body != null) body.position = position;
                transform.position = position;
                data.SetPosition(position);
                data.Set(AlignGroundKey, false);
            }
            return false;
        }
    }
}
