using HarmonyLib;
using UnityEngine;
using Vampirizm.Combat;
using Vampirizm.Conversion;
using Vampirizm.Core;
using Vampirizm.Feeding;
using Vampirizm.Skills;

namespace Vampirizm.Networking
{
    public enum DrainStatus { Ok, Rejected, TooFar, NotDonor, Dead, Busy, Stale, Expired }

    internal static class DrainNetwork
    {
        internal const string DrainRpc = "Vampirizm_Drain";
        internal const string DrainResultRpc = "Vampirizm_DrainResult";
        internal const string BiteRpc = "Vampirizm_Bite";
        internal const string BiteResultRpc = "Vampirizm_BiteResult";
        internal const string ReleaseRpc = "Vampirizm_DrainRelease";
        internal const string DrainedKey = "com.igentuman.vampirizm.drained";
        private const float DistanceTolerance = 2f;
        private static ZRoutedRpc _registeredOn;

        internal static void RegisterCharacter(Character character)
        {
            var view = character.GetComponent<ZNetView>();
            if (view == null || view.GetZDO() == null) return;
            if (character is Player player)
                view.Register<ZPackage>(BiteRpc, (sender, package) => OnBite(player, sender, package));
            else
            {
                view.Register<ZPackage>(DrainRpc, (sender, package) => OnDrain(character, sender, package));
                view.Register<ZPackage>(ReleaseRpc, (sender, package) => OnRelease(character, sender, package));
            }
        }

        internal static void RegisterRouted()
        {
            ZRoutedRpc routed = ZRoutedRpc.instance;
            if (routed == null || routed == _registeredOn) return;
            _registeredOn = routed;
            routed.Register<ZPackage>(DrainResultRpc, OnDrainResult);
            routed.Register<ZPackage>(BiteResultRpc, OnBiteResult);
        }

        internal static float Timeout(float interval) => interval * 2.5f + 1f;

        // ---- Vampire side: requests ----

        internal static void RequestDrain(Character target, Player attacker, int session, int tick)
        {
            var package = new ZPackage();
            package.Write(attacker.GetZDOID());
            package.Write(session);
            package.Write(tick);
            package.Write(VampirismSkill.Level(attacker));
            package.Write(attacker.GetSkillLevel(global::Skills.SkillType.BloodMagic));
            target.GetComponent<ZNetView>().InvokeRPC(DrainRpc, package);
        }

        internal static void RequestRelease(Character target, int session)
        {
            var view = target != null ? target.GetComponent<ZNetView>() : null;
            if (view == null || !view.IsValid()) return;
            var package = new ZPackage();
            package.Write(session);
            view.InvokeRPC(ReleaseRpc, package);
        }

        internal static void RequestBite(Player target, ZDOID attacker, string attackerName)
        {
            var package = new ZPackage();
            package.Write(attacker);
            package.Write(attackerName ?? "");
            target.GetComponent<ZNetView>().InvokeRPC(BiteRpc, package);
        }

        // ---- Victim owner side ----

        private static bool Authenticate(long sender, ZDOID attacker, Character victim, out ZDO attackerZdo)
        {
            attackerZdo = ZDOMan.instance?.GetZDO(attacker);
            if (attackerZdo == null || attackerZdo.GetOwner() != sender || !attackerZdo.GetBool(VampireNetwork.VampireKey)) return false;
            // The victim owner can still see the bat's position from before the pull.
            float range = (attackerZdo.GetBool(VampireNetwork.BatFormKey)
                ? DrainRules.BatRange : Plugin.Instance.Settings.BiteRange.Value) + DistanceTolerance;
            Vector3 position = attackerZdo.GetPosition();
            return (position - DrainTargeting.ClosestPoint(victim, position)).sqrMagnitude <= range * range;
        }

        private static void OnDrain(Character victim, long sender, ZPackage package)
        {
            var view = victim.GetComponent<ZNetView>();
            if (Plugin.Instance == null || view == null || !view.IsValid() || !view.IsOwner()) return;
            ZDOID attacker = package.ReadZDOID();
            int session = package.ReadInt();
            int tick = package.ReadInt();
            float vampirismLevel = package.ReadSingle();
            float bloodMagicLevel = package.ReadSingle();
            DrainStatus status = Drain(victim, view, sender, attacker, session, tick, vampirismLevel, bloodMagicLevel,
                out float blood, out bool xpAllowed, out bool died);
            var reply = new ZPackage();
            reply.Write(session);
            reply.Write(tick);
            reply.Write((int)status);
            reply.Write(blood);
            reply.Write(xpAllowed);
            reply.Write(died);
            ZRoutedRpc.instance.InvokeRoutedRPC(sender, DrainResultRpc, reply);
        }

        private static DrainStatus Drain(Character victim, ZNetView view, long sender, ZDOID attacker, int session, int tick,
            float vampirismLevel, float bloodMagicLevel,
            out float blood, out bool xpAllowed, out bool died)
        {
            blood = 0f;
            xpAllowed = false;
            died = false;
            var settings = Plugin.Instance.Settings;
            if (victim.IsDead() || victim.GetHealth() <= 0f) return DrainStatus.Dead;
            if (!Authenticate(sender, attacker, victim, out ZDO attackerZdo))
            {
                ZDO zdo = ZDOMan.instance?.GetZDO(attacker);
                return zdo != null && zdo.GetOwner() == sender && zdo.GetBool(VampireNetwork.VampireKey) ? DrainStatus.TooFar : DrainStatus.Rejected;
            }
            if (!DonorRegistry.CanFeed(victim)) return DrainStatus.NotDonor;

            var state = DrainVictim.Ensure(victim);
            float interval = settings.BiteInterval.Value;
            int maxTicks = DrainRules.SessionTicks(settings.BiteMaxDuration.Value, interval) + 1;
            DrainVerdict verdict = state.Ledger.Accept(sender, session, tick, Time.time, Timeout(interval), maxTicks);
            if (verdict != DrainVerdict.Accepted)
                return verdict == DrainVerdict.Busy ? DrainStatus.Busy : verdict == DrainVerdict.Stale ? DrainStatus.Stale : DrainStatus.Expired;
            state.Held = DonorRegistry.CanHold(victim);
            bool batBite = attackerZdo.GetBool(VampireNetwork.BatFormKey);
            state.SetGlue(state.Held && !batBite && DrainRules.CanLift(DonorRegistry.PrefabId(victim)) ? attacker : ZDOID.None);
            if (tick <= DrainRules.ClaimTick) return DrainStatus.Ok;

            ZDO victimZdo = view.GetZDO();
            float before = victim.GetHealth();
            float hpLostBefore = victimZdo.GetFloat(VampireNetwork.HpLostKey);
            var hit = new HitData();
            float requestedDamage = batBite ? settings.BatBiteDamage.Value : settings.BiteDamage.Value;
            requestedDamage *= VampireDamageRules.DrainMultiplier(vampirismLevel, bloodMagicLevel);
            requestedDamage *= SacrificeBonusRules.Multiplier(VampireNetwork.Bonus(attackerZdo, "drain_damage_percent"));
            requestedDamage *= 1f + BloodEssenceProgression.Bonus(VampireNetwork.EssenceCount(attackerZdo, BloodEssenceKind.Serpent),
                0.05f, attackerZdo.GetBool(VampireNetwork.BloodRageKey));
            hit.m_damage.m_damage = DrainRules.DealtDamage(requestedDamage, before);
            hit.m_attacker = attacker;
            hit.m_hitType = HitData.HitType.PlayerHit;
            hit.m_point = victim.GetCenterPoint();
            hit.m_dir = (victim.transform.position - ZDOMan.instance.GetZDO(attacker).GetPosition()).normalized;
            victim.Damage(hit);
            float after = victim.GetHealth();
            float dealt = Mathf.Max(0f, before - after);
            if (after <= 0f)
            {
                // The lifetime limit can kill the victim after the hit has dealt its damage.
                float trackedDamage = victimZdo.GetFloat(VampireNetwork.HpLostKey) - hpLostBefore;
                if (trackedDamage > 0f) dealt = Mathf.Min(dealt, trackedDamage);
            }
            blood = batBite
                ? settings.BatBiteBlood.Value * Mathf.Clamp01(dealt / Mathf.Max(0.1f, requestedDamage))
                : DrainRules.Blood(dealt, settings.BloodPerDamage.Value);

            float drained = victimZdo.GetFloat(DrainedKey) + dealt;
            victimZdo.Set(DrainedKey, drained);
            xpAllowed = drained <= victim.GetMaxHealth();
            died = victim.IsDead() || after <= 0f;
            if (died) state.Release();
            return DrainStatus.Ok;
        }

        private static void OnRelease(Character victim, long sender, ZPackage package)
        {
            var view = victim.GetComponent<ZNetView>();
            if (view == null || !view.IsValid() || !view.IsOwner()) return;
            int session = package.ReadInt();
            var state = victim.GetComponent<DrainVictim>();
            if (state != null && state.Ledger.Attacker == sender && state.Ledger.Session == session) state.Release();
        }

        private static void OnBite(Player victim, long sender, ZPackage package)
        {
            if (Plugin.Instance == null || victim != Player.m_localPlayer) return;
            ZDOID attacker = package.ReadZDOID();
            string attackerName = package.ReadString();
            BiteConversionResult result = Authenticate(sender, attacker, victim, out _)
                ? VampireConversion.AcceptBite(victim, attackerName)
                : BiteConversionResult.Rejected;
            var reply = new ZPackage();
            reply.Write((int)result);
            reply.Write(victim.GetPlayerName());
            ZRoutedRpc.instance.InvokeRoutedRPC(sender, BiteResultRpc, reply);
        }

        // ---- Vampire side: confirmations ----

        private static void OnDrainResult(long sender, ZPackage package)
        {
            var controller = VampireController.Local;
            if (controller == null) return;
            int session = package.ReadInt();
            int tick = package.ReadInt();
            var status = (DrainStatus)package.ReadInt();
            float blood = package.ReadSingle();
            bool xpAllowed = package.ReadBool();
            bool died = package.ReadBool();
            controller.Drain.OnResult(session, tick, status, blood, xpAllowed, died);
        }

        private static void OnBiteResult(long sender, ZPackage package)
        {
            var player = Player.m_localPlayer;
            if (player == null) return;
            var result = (BiteConversionResult)package.ReadInt();
            string victimName = package.ReadString();
            string key;
            switch (result)
            {
                case BiteConversionResult.Converted: key = "$vampirizm_bite_converted"; break;
                case BiteConversionResult.Refused: key = "$vampirizm_bite_refused"; break;
                case BiteConversionResult.AlreadyVampire: key = "$vampirizm_bite_already"; break;
                case BiteConversionResult.Disabled: key = "$vampirizm_bite_disabled"; break;
                default: key = "$vampirizm_bite_failed"; break;
            }
            player.Message(MessageHud.MessageType.Center, global::Localization.instance.Localize(key, victimName));
        }
    }

    internal sealed class DrainVictim : MonoBehaviour
    {
        private const float MouthHeight = 1.45f;
        private const float BodyGap = 0.05f;
        private const float PullRate = 6f;
        private static readonly AccessTools.FieldRef<Character, Rigidbody> Body = AccessTools.FieldRefAccess<Character, Rigidbody>("m_body");

        private ZNetView _view;
        private Character _character;
        private ZDOID _glueTo = ZDOID.None;
        private Player _vampire;
        internal readonly DrainLedger Ledger = new DrainLedger();
        internal bool Held { get; set; }

        internal static DrainVictim Ensure(Character character)
            => character.GetComponent<DrainVictim>() ?? character.gameObject.AddComponent<DrainVictim>();

        internal static bool IsHeld(Component ai)
        {
            var victim = ai.GetComponent<DrainVictim>();
            return victim != null && victim.Held;
        }

        private void Awake()
        {
            _view = GetComponent<ZNetView>();
            _character = GetComponent<Character>();
        }

        internal void SetGlue(ZDOID vampire)
        {
            if (vampire == _glueTo) return;
            _glueTo = vampire;
            _vampire = null;
        }

        internal void FixedStep(float dt)
        {
            if (!Held || _glueTo.IsNone() || _character == null || _view == null || !_view.IsOwner()) return;
            if (_vampire == null)
            {
                GameObject instance = ZNetScene.instance != null ? ZNetScene.instance.FindInstance(_glueTo) : null;
                _vampire = instance != null ? instance.GetComponent<Player>() : null;
                if (_vampire == null) return;
            }
            Rigidbody body = Body(_character);
            if (body == null) return;
            Vector3 forward = _vampire.transform.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.001f) return;
            forward.Normalize();

            CapsuleCollider capsule = _character.GetCollider();
            Vector3 scale = transform.lossyScale;
            Vector3 center = capsule != null ? Vector3.Scale(capsule.center, scale) : Vector3.up * 0.5f;
            float halfWidth = capsule == null ? 0.3f : (capsule.direction == 0 ? capsule.height * 0.5f : capsule.radius) * scale.x;

            Quaternion rotation = Quaternion.LookRotation(Vector3.Cross(Vector3.up, forward));
            Vector3 mouth = _vampire.transform.position + Vector3.up * MouthHeight +
                forward * (_vampire.GetRadius() + halfWidth + BodyGap);
            Vector3 position = mouth - rotation * center;

            float t = 1f - Mathf.Exp(-PullRate * dt);
            position = Vector3.Lerp(body.position, position, t);
            rotation = Quaternion.Slerp(body.rotation, rotation, t);
            body.position = position;
            body.rotation = rotation;
            transform.SetPositionAndRotation(position, rotation);
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
        }

        private void Update()
        {
            if (!Held) return;
            float timeout = Plugin.Instance != null ? DrainNetwork.Timeout(Plugin.Instance.Settings.BiteInterval.Value) : 0f;
            if (_view == null || !_view.IsValid() || !_view.IsOwner() || !Ledger.IsActive(Time.time, timeout)) Release();
        }

        internal void Release()
        {
            Ledger.Release();
            Held = false;
            SetGlue(ZDOID.None);
        }
    }
}
