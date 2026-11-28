using HarmonyLib;
using UnityEngine;
using Vampirizm.Feeding;

namespace Vampirizm.Abilities
{
    internal sealed class DrainApproach
    {
        private const float Clearance = 0.05f;
        private const float StepHeight = 0.3f;
        private static readonly int Mask = LayerMask.GetMask("Default", "Default_small", "static_solid", "piece",
            "terrain", "blocker", "vehicle", "character", "character_net", "character_noenv");
        private static readonly AccessTools.FieldRef<Character, Rigidbody> Body =
            AccessTools.FieldRefAccess<Character, Rigidbody>("m_body");
        private static readonly AccessTools.FieldRef<Character, Vector3> CurrentVel =
            AccessTools.FieldRefAccess<Character, Vector3>("m_currentVel");
        private static readonly AccessTools.FieldRef<Character, Vector3> GroundNormal =
            AccessTools.FieldRefAccess<Character, Vector3>("m_lastGroundNormal");
        private static readonly AccessTools.FieldRef<Character, Vector3> LookDir =
            AccessTools.FieldRefAccess<Character, Vector3>("m_lookDir");

        private readonly Player _player;
        private Character _target;
        private bool _flying;
        private Vector3 _direction;
        private float _distance, _travelled, _elapsed, _until;
        internal bool Active { get; private set; }

        internal DrainApproach(Player player) => _player = player;

        internal void Begin(Character target, bool flying)
        {
            End();
            if (_player.IsSwimming()) return;
            _direction = target.transform.position - _player.transform.position;
            _direction.y = 0f;
            if (_direction.sqrMagnitude >= 0.0001f)
            {
                _direction.Normalize();
                LookDir(_player) = _direction;
                _player.transform.rotation = Quaternion.LookRotation(_direction);
            }
            else if (!flying) return;

            if (flying)
                _distance = Mathf.Clamp(DrainTargeting.Separation(_player, target).magnitude - Clearance, 0f, DrainRules.BatRange);
            else
            {
                Vector3 center = _player.GetCenterPoint();
                Vector3 surface = DrainTargeting.ClosestPoint(target, center);
                _distance = Mathf.Clamp(Vector3.Dot(surface - center, _direction) - _player.GetRadius() - Clearance,
                    0f, Plugin.Instance.Settings.BiteRange.Value);
            }
            if (_distance <= 0.005f) return;
            _flying = flying;
            _target = target;
            _travelled = _elapsed = 0f;
            _until = Time.time + DrainRules.ApproachDuration + 0.15f;
            Active = true;
        }

        internal void Update()
        {
            if (Active && (Interrupted() || Time.time >= _until)) End();
        }

        internal void FixedStep(float dt, Vector3 walkingVelocity)
        {
            if (!Active || dt <= 0f) return;
            if (Interrupted()) { End(); return; }
            Rigidbody body = Body(_player);
            CapsuleCollider capsule = _player.GetCollider();
            if (body == null || capsule == null) { End(); return; }
            if (_elapsed >= DrainRules.ApproachDuration)
            {
                Write(body, Vector3.zero, walkingVelocity);
                End();
                return;
            }
            _elapsed = Mathf.Min(_elapsed + dt, DrainRules.ApproachDuration);
            float wanted = Mathf.Max(0f, _distance * DrainRules.ApproachTravel(_elapsed) - _travelled);
            Vector3 direction = _direction;
            if (_flying)
            {
                Vector3 separation = DrainTargeting.Separation(_player, _target);
                float remaining = Mathf.Max(0f, separation.magnitude - Clearance);
                if (remaining <= 0.005f)
                {
                    Write(body, Vector3.zero, walkingVelocity);
                    End();
                    return;
                }
                direction = separation.normalized;
                wanted = Mathf.Min(wanted, remaining);
            }
            else if (_player.IsOnGround())
                direction = Vector3.ProjectOnPlane(_direction, GroundNormal(_player)).normalized;
            float distance = ClearDistance(body, capsule, direction, wanted);
            _travelled += distance;
            Write(body, direction * (distance / dt), walkingVelocity);
            if (distance + 0.0001f < wanted) End();
        }

        private float ClearDistance(Rigidbody body, CapsuleCollider capsule, Vector3 direction, float distance)
        {
            bool useStepClearance = !_flying && _player.IsOnGround();
            Vector3 scale = capsule.transform.lossyScale;
            float fullRadius = capsule.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z));
            float radius = fullRadius * 0.95f;
            float half = Mathf.Max(0f, capsule.height * Mathf.Abs(scale.y) * 0.5f - fullRadius);
            Vector3 center = capsule.transform.TransformPoint(capsule.center);
            Vector3 top = center + Vector3.up * half;
            Vector3 bottom = center - Vector3.up * (useStepClearance ? Mathf.Max(-half, half - StepHeight) : half);
            foreach (Collider other in Physics.OverlapCapsule(top, bottom, radius, Mask, QueryTriggerInteraction.Ignore))
            {
                if (IsSelf(other, body)) continue;
                if (Physics.ComputePenetration(capsule, capsule.transform.position, capsule.transform.rotation,
                    other, other.transform.position, other.transform.rotation, out Vector3 normal, out float depth) &&
                    depth > 0.02f && Vector3.Dot(normal, direction) < -0.05f && (_flying || normal.y < 0.5f))
                    return 0f;
            }
            foreach (RaycastHit hit in Physics.CapsuleCastAll(top, bottom, radius, direction, distance + Clearance,
                Mask, QueryTriggerInteraction.Ignore))
            {
                if (IsSelf(hit.collider, body) || Vector3.Dot(hit.normal, direction) >= -0.01f ||
                    (useStepClearance && hit.normal.y >= 0.5f)) continue;
                distance = Mathf.Min(distance, Mathf.Max(0f, hit.distance - Clearance));
            }
            return distance;
        }

        private bool IsSelf(Collider collider, Rigidbody body)
            => collider.attachedRigidbody == body || collider.transform.IsChildOf(_player.transform);

        private void Write(Rigidbody body, Vector3 step, Vector3 walkingVelocity)
        {
            Vector3 before = body.linearVelocity, walking = CurrentVel(_player);
            Vector3 queued = new Vector3(walking.x - walkingVelocity.x, 0f, walking.z - walkingVelocity.z);
            if (_player.IsOnGround() && queued.sqrMagnitude > 0.0001f)
            {
                if (queued.magnitude > 20f) queued = queued.normalized * 20f;
                body.AddForce(-queued, ForceMode.VelocityChange);
            }
            before.x = step.x;
            before.z = step.z;
            if (_flying) before.y = step.y;
            else if (step.y > 0f) before.y = Mathf.Max(before.y, step.y);
            body.linearVelocity = before;
        }

        private bool Interrupted()
        {
            var view = _target != null ? _target.GetComponent<ZNetView>() : null;
            return _target == null || _target.IsDead() || view == null || !view.IsValid() || _player.IsDead() ||
                _player.IsStaggering() || _player.IsKnockedBack() || _player.IsTeleporting() || _player.InDodge() ||
                _player.IsAttached() || _player.IsSwimming();
        }

        internal void End()
        {
            Active = false;
            _target = null;
        }
    }
}
