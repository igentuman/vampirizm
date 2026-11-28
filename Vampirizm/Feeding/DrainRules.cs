using System;
using System.Collections.Generic;
using Vampirizm.Core;

namespace Vampirizm.Feeding
{
    public enum DrainVerdict { Accepted, Busy, Stale, Expired }

    public static class DrainRules
    {
        public const float DefaultRange = 1f;
        public const float BatRange = 4f;
        public const float ScanAngle = 45f;
        public const float ApproachDuration = 0.18f;

        public static bool CanLift(string prefabId) => prefabId == "Boar" || prefabId == "Neck" || prefabId == "Hare";

        public static bool IsInScan(float distanceSquared, float forwardDot, float range)
            => BloodRules.IsFinite(distanceSquared) && BloodRules.IsFinite(forwardDot) && BloodRules.IsFinite(range) &&
               distanceSquared >= 0f && range > 0f && distanceSquared <= range * range &&
               forwardDot >= (float)Math.Cos(ScanAngle * 0.5 * Math.PI / 180.0);

        public static float ApproachTravel(float elapsed)
        {
            if (!BloodRules.IsFinite(elapsed)) return 0f;
            float t = Math.Max(0f, Math.Min(1f, elapsed / ApproachDuration));
            return t * t * (3f - 2f * t);
        }

        public static bool IsDonor(string prefabId, ISet<string> allowed, ISet<string> denied)
            => !string.IsNullOrEmpty(prefabId) && !denied.Contains(prefabId) && allowed.Contains(prefabId);

        public static float DealtDamage(float requested, float health)
        {
            if (!BloodRules.IsFinite(requested) || !BloodRules.IsFinite(health)) return 0f;
            return Math.Max(0f, Math.Min(requested, health));
        }

        public static float Blood(float dealtDamage, float bloodPerDamage)
            => BloodRules.IsFinite(dealtDamage) && BloodRules.IsFinite(bloodPerDamage)
                ? Math.Max(0f, dealtDamage) * Math.Max(0f, bloodPerDamage) : 0f;

        public static float Experience(float acceptedBlood, float xpPerBlood, bool victimAllowsXp)
            => victimAllowsXp ? Blood(acceptedBlood, xpPerBlood) : 0f;

        public static float ItemExperience(float acceptedBlood, float offeredBlood, float xpPerBlood)
        {
            if (!BloodRules.IsFinite(offeredBlood) || offeredBlood <= 0f) return 0f;
            float accepted = BloodRules.Clamp(acceptedBlood, offeredBlood);
            float efficiency = Math.Min(1f, 0.5f + accepted / offeredBlood);
            return Blood(accepted, xpPerBlood) * efficiency;
        }

        public static int MaxTicks(float maxDuration, float interval)
        {
            if (!BloodRules.IsFinite(maxDuration) || !BloodRules.IsFinite(interval) || interval <= 0f) return 1;
            return Math.Max(1, (int)Math.Ceiling(maxDuration / interval));
        }

        public const int ClaimTick = 1;

        public static int SessionTicks(float maxDuration, float interval) => ClaimTick + MaxTicks(maxDuration, interval);

        public static float TickOffset(int tick, float maxDuration, float interval)
        {
            if (tick <= ClaimTick) return 0f;
            if (!BloodRules.IsFinite(maxDuration) || !BloodRules.IsFinite(interval) || interval <= 0f) return 0f;
            return Math.Min((tick - ClaimTick) * interval, Math.Max(0f, maxDuration));
        }
    }

    public sealed class DrainLedger
    {
        private bool _active;
        private long _attacker;
        private int _session;
        private int _tick;
        private float _last;

        public bool IsActive(float now, float timeout) => _active && now - _last <= timeout;
        public long Attacker => _attacker;
        public int Session => _session;

        public DrainVerdict Accept(long attacker, int session, int tick, float now, float timeout, int maxTicks)
        {
            bool active = IsActive(now, timeout);
            if (active && (attacker != _attacker || session != _session)) return DrainVerdict.Busy;
            if (!active)
            {
                if (tick != 1) return DrainVerdict.Stale;
                _active = true;
                _attacker = attacker;
                _session = session;
                _tick = 0;
            }
            if (tick != _tick + 1) return DrainVerdict.Stale;
            if (tick > maxTicks) return DrainVerdict.Expired;
            _tick = tick;
            _last = now;
            return DrainVerdict.Accepted;
        }

        public void Release() => _active = false;
    }

    public sealed class DrainTracker
    {
        public int Session { get; private set; }
        public int Tick { get; private set; }
        public bool Awaiting { get; private set; }

        public void Start(int session)
        {
            Session = session;
            Tick = 0;
            Awaiting = false;
        }

        public int Next()
        {
            Tick++;
            Awaiting = true;
            return Tick;
        }

        public bool Confirm(int session, int tick)
        {
            if (!Awaiting || session != Session || tick != Tick) return false;
            Awaiting = false;
            return true;
        }
    }
}
