using System;
using UnityEngine;
using Vampirizm.Abilities;
using Vampirizm.Core;
using Vampirizm.Feeding;

namespace Vampirizm.Networking
{
    internal static class BloodRageNetwork
    {
        internal const string SessionStartedKey = "com.igentuman.vampirizm.ragestart";
        internal const string SessionKey = "com.igentuman.vampirizm.ragesession";
        private const string SessionRpc = "Vampirizm_RageSession", AttackRpc = "Vampirizm_RageAttack",
            CancelRpc = "Vampirizm_RageCancel", HitRpc = "Vampirizm_RageHit", ResultRpc = "Vampirizm_RageResult", SplashRpc = "Vampirizm_RageCut";
        private static ZRoutedRpc _registered;
        internal static double WorldTime => ZNet.instance != null ? ZNet.instance.GetTimeSeconds() : 0d;
        // Use the world clock only to align a newly received attack with its sender.
        // Hunt night holds can rewind that clock during a live session.
        private static double LocalTime => Time.realtimeSinceStartupAsDouble;

        internal static void Register(Character character)
        {
            var view = character.GetComponent<ZNetView>();
            if (view == null || !view.IsValid() || character.GetComponent<BloodRagePeerState>() != null) return;
            BloodRageAttackLedger state = character.gameObject.AddComponent<BloodRagePeerState>().Ledger;
            view.Register<ZPackage>(HitRpc, (sender, package) => OnHit(character, state, sender, package));
            if (!(character is Player player)) return;
            view.Register<Vector3, Vector3, bool>(SplashRpc, (sender, point, cut, heavy) =>
            {
                if (sender == view.GetZDO().GetOwner() && SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
                    BloodSplashEffect.PlayRage(point, cut, heavy);
            });
            view.Register<ZPackage>(SessionRpc, (sender, package) =>
            {
                if (sender != view.GetZDO().GetOwner()) return;
                int session = package.ReadInt();
                state.Begin(session, LocalTime);
            });
            view.Register<ZPackage>(AttackRpc, (sender, package) =>
            {
                if (sender != view.GetZDO().GetOwner()) return;
                int session = package.ReadInt(), sequence = package.ReadInt(), phase = package.ReadInt();
                float duration = package.ReadSingle();
                double started = package.ReadDouble();
                Vector3 direction = package.ReadVector3();
                if (float.IsNaN(direction.sqrMagnitude) || float.IsInfinity(direction.sqrMagnitude) || direction.sqrMagnitude < 0.5f) return;
                direction.Normalize();
                double worldTime = WorldTime, localTime = LocalTime;
                double age = worldTime - started;
                ZDO zdo = view.GetZDO();
                if (session != state.Session && zdo.GetBool(VampireNetwork.BloodRageKey) && zdo.GetInt(SessionKey) == session)
                {
                    double began = zdo.GetLong(SessionStartedKey) / (double)TimeSpan.TicksPerSecond;
                    if (began <= worldTime && worldTime - began <= BloodRageRules.Duration)
                        state.Begin(session, localTime - (worldTime - began));
                }
                if (!state.Attack(session, sequence, phase, duration, localTime - age, localTime)) return;
                if (player != Player.m_localPlayer)
                    player.GetComponent<VampireController>()?.BloodRage?.Combat.Observe(phase, duration, (float)Math.Max(0d, age), direction);
            });
            view.Register<ZPackage>(CancelRpc, (sender, package) =>
            {
                if (sender != view.GetZDO().GetOwner()) return;
                int session = package.ReadInt(), sequence = package.ReadInt();
                if (!state.Cancel(session, sequence, LocalTime)) return;
                if (player != Player.m_localPlayer) player.GetComponent<VampireController>()?.BloodRage?.Combat.Cancel();
            });
        }

        internal static void RegisterRouted()
        {
            if (ZRoutedRpc.instance == null || _registered == ZRoutedRpc.instance) return;
            _registered = ZRoutedRpc.instance;
            _registered.Register<ZPackage>(ResultRpc, (sender, package) =>
            {
                int session = package.ReadInt(), sequence = package.ReadInt();
                ZDOID target = package.ReadZDOID();
                bool donor = package.ReadBool();
                Vector3 point = package.ReadVector3();
                Vector3 cut = package.GetPos() < package.Size() ? package.ReadVector3() : Vector3.forward;
                bool heavy = package.GetPos() < package.Size() && package.ReadBool();
                VampireController.Local?.BloodRage?.Combat.Confirm(sender, session, sequence, target, donor, point, cut, heavy);
            });
        }

        internal static void PublishSession(Player player, int session)
        {
            var view = player.GetComponent<ZNetView>();
            if (view == null || !view.IsValid() || !view.IsOwner()) return;
            var package = new ZPackage();
            package.Write(session);
            view.InvokeRPC(ZNetView.Everybody, SessionRpc, package);
        }

        internal static void PublishAttack(Player player, int session, int sequence, int phase, float duration, double started, Vector3 direction)
        {
            var package = new ZPackage();
            package.Write(session); package.Write(sequence); package.Write(phase); package.Write(duration); package.Write(started); package.Write(direction);
            player.GetComponent<ZNetView>().InvokeRPC(ZNetView.Everybody, AttackRpc, package);
        }

        internal static void PublishSplash(Player player, Vector3 point, Vector3 cut, bool heavy)
            => player.GetComponent<ZNetView>().InvokeRPC(ZNetView.Everybody, SplashRpc, point, cut, heavy);

        internal static void PublishCancel(Player player, int session, int sequence)
        {
            var view = player.GetComponent<ZNetView>();
            if (view == null || !view.IsValid() || !view.IsOwner()) return;
            var package = new ZPackage();
            package.Write(session); package.Write(sequence);
            view.InvokeRPC(ZNetView.Everybody, CancelRpc, package);
        }

        internal static void RequestHit(Character target, Player player, int session, int sequence, int phase, HitData hit, Vector3 cut)
        {
            var package = new ZPackage();
            package.Write(player.GetZDOID()); package.Write(session); package.Write(sequence); package.Write(phase);
            hit.Serialize(ref package);
            package.Write(cut);
            target.GetComponent<ZNetView>().InvokeRPC(HitRpc, package);
        }

        private static void OnHit(Character victim, BloodRageAttackLedger victimState, long sender, ZPackage package)
        {
            var view = victim.GetComponent<ZNetView>();
            if (Plugin.Instance == null || view == null || !view.IsValid() || !view.IsOwner() || victim.IsDead()) return;
            ZDOID attackerId = package.ReadZDOID();
            int session = package.ReadInt(), sequence = package.ReadInt(), phase = package.ReadInt();
            GameObject instance = ZNetScene.instance?.FindInstance(attackerId);
            Player attacker = instance != null ? instance.GetComponent<Player>() : null;
            var attackerView = attacker != null ? attacker.GetComponent<ZNetView>() : null;
            var attackState = attacker != null ? attacker.GetComponent<BloodRagePeerState>()?.Ledger : null;
            if (attackerView == null || !attackerView.IsValid() || attackerView.GetZDO().GetOwner() != sender || attacker.IsDead() ||
                !VampireNetwork.IsVampire(attacker)) return;
            double now = LocalTime;
            if (attackState == null || !attackState.CanHit(session, sequence, phase, now))
            {
                LogHitRejection(sequence, phase, "attack session or hit window invalid");
                return;
            }
            if (!BloodRageCombat.ValidTarget(attacker, victim))
            {
                LogHitRejection(sequence, phase, "target excluded by owner");
                return;
            }
            Vector3 origin = attacker.GetCenterPoint();
            Vector3 point = victim.GetCollider() != null ? victim.GetCollider().ClosestPoint(origin) : victim.GetCenterPoint();
            if (Vector3.Distance(origin, point) > BloodRageCombatRules.Reach + 1.5f)
            {
                LogHitRejection(sequence, phase, "outside reach on target owner");
                return;
            }
            if (BloodRageCombat.Obstructed(origin, point, victim.gameObject))
            {
                LogHitRejection(sequence, phase, "obstructed on target owner");
                return;
            }
            var hit = new HitData();
            hit.Deserialize(ref package);
            Vector3 cut = package.GetPos() < package.Size() ? package.ReadVector3() : attacker.transform.forward;
            float magnitude = cut.sqrMagnitude;
            cut = magnitude > 0.01f && magnitude < 2f ? cut.normalized : attacker.transform.forward;
            float damage = hit.m_damage.m_slash;
            if (float.IsNaN(damage) || float.IsInfinity(damage) || damage <= 0f || damage > 100000f ||
                !victimState.AcceptVictim(attackerId.ToString(), session, sequence, now)) return;
            hit = new HitData { m_damage = new HitData.DamageTypes { m_slash = damage } };
            hit.SetAttacker(attacker);
            hit.m_ignorePVP = false;
            hit.m_blockable = hit.m_dodgeable = true;
            hit.m_statusEffectHash = 99999; // Native Unarmed kill classification.
            hit.m_skill = global::Skills.SkillType.Unarmed;
            hit.m_skillRaiseAmount = 0f; // Award once on the attacker, after a positive confirmation.
            hit.m_backstabBonus = attacker.m_unarmedWeapon.m_itemData.m_shared.m_backstabBonus;
            hit.m_staggerMultiplier = attacker.m_unarmedWeapon.m_itemData.m_shared.m_attack.m_staggerMultiplier;
            hit.m_pushForce = attacker.m_unarmedWeapon.m_itemData.m_shared.m_attackForce;
            hit.m_healthReturn = hit.m_eitrAdd = 0f;
            hit.m_hitType = HitData.HitType.PlayerHit;
            hit.m_point = point;
            hit.m_dir = (point - origin).normalized;
            bool donor = DonorRegistry.CanFeed(victim); // Capture before a potentially lethal hit.
            float health = victim.GetHealth();
            ZDOID victimId = view.GetZDO().m_uid;
            victim.Damage(hit);
            if (victim.GetHealth() >= health)
            {
                LogHitRejection(sequence, phase, "damage did not reduce target health");
                return;
            }
            var reply = new ZPackage();
            reply.Write(session); reply.Write(sequence); reply.Write(victimId); reply.Write(donor); reply.Write(point);
            reply.Write(cut); reply.Write(phase >= 3);
            ZRoutedRpc.instance?.InvokeRoutedRPC(sender, ResultRpc, reply);
        }

        private static void LogHitRejection(int sequence, int phase, string reason)
            => Plugin.LogInfo($"[RageHit] sequence={sequence} phase={phase} hit reached target owner: {reason}");
    }

    internal sealed class BloodRagePeerState : MonoBehaviour
    {
        internal readonly BloodRageAttackLedger Ledger = new BloodRageAttackLedger();
    }
}
