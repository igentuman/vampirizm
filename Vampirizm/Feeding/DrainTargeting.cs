using UnityEngine;

namespace Vampirizm.Feeding
{
    internal static class DrainTargeting
    {
        internal static float DistanceSquared(Player vampire, Character victim)
            => Separation(vampire, victim).sqrMagnitude;

        internal static Vector3 Separation(Player vampire, Character victim)
        {
            Vector3 center = vampire.GetCenterPoint();
            Vector3 victimPoint = ClosestPoint(victim, center);
            CapsuleCollider capsule = vampire.GetCollider();
            Vector3 vampirePoint = capsule != null ? capsule.ClosestPoint(victimPoint) : center;
            return victimPoint - vampirePoint;
        }

        internal static Vector3 ClosestPoint(Character victim, Vector3 point)
        {
            CapsuleCollider capsule = victim.GetCollider();
            return capsule != null ? capsule.ClosestPoint(point) : victim.GetCenterPoint();
        }
    }
}
