using System;
using System.Collections.Generic;
using System.Linq;
using Jotunn.Entities;
using Jotunn.Managers;
using Newtonsoft.Json;
using UnityEngine;
using Vampirizm.Building;
using Vampirizm.Networking;

namespace Vampirizm.Hunts
{
    internal static class BloodHuntServer
    {
        private const string LedgerPrefab = "VampirizmHuntLedger";
        private const string LedgerKey = "vampirizm_hunts_1";
        internal const string AttemptKey = "vampirizm_hunt_id";
        internal const string HunterKey = "vampirizm_hunt_owner";
        private const string SlotKey = "vampirizm_hunt_slot";
        internal const string TypeKey = "vampirizm_hunt_type";
        internal const string EssenceOnClaimKey = "vampirizm_hunt_essence_on_claim";
        internal const string HomeKey = "vampirizm_hunt_home";
        internal const string CenterKey = "vampirizm_hunt_center";
        private const float RetreatStepLength = 5f;
        private const float VisibleHandoffDistance = 60f;

        private static readonly Dictionary<long, HuntRound> Rounds = new Dictionary<long, HuntRound>();
        private static readonly Dictionary<long, float> NextAssignment = new Dictionary<long, float>();
        private static ZDO _ledger;
        private static bool _loaded, _blocked, _hadPlayers, _hostJoined;
        private static double _lastTick, _nextSave, _nextArrival, _nextRetreat;
        private static readonly List<long> Obsolete = new List<long>();

        internal static bool HoldsNight => Rounds.Values.Any(round => round.State.Phase == HuntPhase.Active);

        internal static void RegisterPrefab()
        {
            var prefab = PrefabManager.Instance.CreateEmptyPrefab(LedgerPrefab, true);
            prefab.GetComponent<ZNetView>().m_persistent = true;
            PrefabManager.Instance.AddPrefab(new CustomPrefab(prefab, false));
        }

        internal static bool IsTarget(ZDO data) => data != null && !string.IsNullOrEmpty(data.GetString(AttemptKey));

        private static bool Load()
        {
            if (_loaded) return !_blocked;
            if (ZNet.instance == null || !ZNet.instance.IsServer() ||
                ZDOMan.instance == null || ZNetScene.instance == null ||
                ZNetScene.instance.GetPrefab(LedgerPrefab) == null) return false;

            _loaded = true;
            _ledger = ZDOExtraData.GetAllZDOIDsWithHash(ZDOExtraData.Type.String, LedgerKey.GetStableHashCode())
                .Select(ZDOMan.instance.GetZDO).FirstOrDefault(data => data?.GetPrefab() == LedgerPrefab.GetStableHashCode());
            if (_ledger == null) return true;
            try
            {
                foreach (var round in JsonConvert.DeserializeObject<List<HuntRound>>(_ledger.GetString(LedgerKey)))
                {
                    if (round?.State == null || round.Targets == null ||
                        round.State.Type < 0 || round.State.Type >= HuntDefinition.All.Length ||
                        string.IsNullOrEmpty(round.State.Id) || !Enum.IsDefined(typeof(HuntPhase), round.State.Phase))
                        throw new JsonException("Invalid hunt record.");
                    Rounds.Add(round.Hunter, round);
                }
                RestoreTargets();
                return true;
            }
            catch (Exception exception)
            {
                _blocked = true;
                Rounds.Clear();
                Plugin.Warn("Could not read the blood hunt ledger: " + exception.Message);
                return false;
            }
        }

        private static void RestoreTargets()
        {
            foreach (var id in ZDOExtraData.GetAllZDOIDsWithHash(ZDOExtraData.Type.String, AttemptKey.GetStableHashCode()))
            {
                var data = ZDOMan.instance.GetZDO(id);
                if (data == null || !Rounds.TryGetValue(data.GetLong(HunterKey), out var round) ||
                    data.GetString(AttemptKey) != round.State.Id) continue;
                int slot = data.GetInt(SlotKey, -1);
                if (slot < 0 || slot >= round.Targets.Count) continue;
                round.Targets[slot].Id = id;
            }
        }

        internal static void Save()
        {
            if (!_loaded || _blocked || (_ledger == null && Rounds.Count == 0)) return;
            if (_ledger == null)
            {
                // Place the world record beyond playable terrain so peers never simulate it.
                int hash = LedgerPrefab.GetStableHashCode();
                _ledger = ZDOMan.instance.CreateNewZDO(new Vector3(20000f, 0f, 20000f), hash);
                _ledger.SetPrefab(hash);
                _ledger.Persistent = true;
            }
            if (!_ledger.IsOwner()) _ledger.SetOwner(ZNet.GetUID());
            _ledger.Set(LedgerKey, JsonConvert.SerializeObject(Rounds.Values));
        }

        internal static void Reset()
        {
            Rounds.Clear();
            NextAssignment.Clear();
            _ledger = null;
            _loaded = _blocked = _hadPlayers = _hostJoined = false;
            _lastTick = _nextSave = _nextArrival = _nextRetreat = 0;
        }

        internal static void Tick()
        {
            if (!Load()) return;
            double now = Time.realtimeSinceStartupAsDouble;
            // The local host stays connected between the old and new player objects on respawn.
            _hostJoined |= !ZNet.instance.IsDedicated() && Player.m_localPlayer != null;
            bool players = _hostJoined || Player.m_localPlayer != null || ZNet.instance.GetPeers().Any(peer => peer.IsReady());
            float elapsed = players && _hadPlayers ? (float)(now - _lastTick) : 0f;
            _lastTick = now;
            _hadPlayers = players;
            if (Rounds.Count == 0) return;

            bool checkArrival = players && now >= _nextArrival;
            if (checkArrival) _nextArrival = now + 0.5;
            bool advanceRetreats = players && now >= _nextRetreat && ZoneSystem.instance != null && WorldGenerator.instance != null;
            if (advanceRetreats) _nextRetreat = now + 1.0;
            Obsolete.Clear();
            foreach (var round in Rounds.Values)
            {
                var state = round.State;
                switch (state.Phase)
                {
                    case HuntPhase.Assigned:
                        if (checkArrival && !round.AwaitingPayment) TryStart(round);
                        break;
                    case HuntPhase.Active:
                        state.Remaining = Mathf.Max(0f, state.Remaining - elapsed);
                        if (state.Remaining == 0f || state.Kills == state.Definition.Count)
                            Finish(round);
                        else if (advanceRetreats && !state.Definition.Sea)
                            AdvanceRetreats(round);
                        break;
                    case HuntPhase.Finished:
                        if (RemoveTargets(round) && round.Claimed) Obsolete.Add(round.Hunter);
                        break;
                }
            }

            foreach (long hunter in Obsolete) Rounds.Remove(hunter);
            if (now >= _nextSave)
            {
                _nextSave = now + 2;
                Save();
            }
            if (HoldsNight) KeepNight();
        }

        internal static void Assign(long sender, ZDOID altarId, int type, int unlocked, string attempt)
        {
            if (!Load() || !TryPlayer(sender, out var player, out long hunter)) return;
            if (!Plugin.Instance.Settings.BloodHuntsEnabled.Value)
            {
                BloodHuntNetwork.Message(sender, "disabled");
                return;
            }
            if (Rounds.TryGetValue(hunter, out var previous) && !previous.Claimed) return;
            if (previous != null && previous.Targets.Any(target => target.Id != ZDOID.None))
            {
                BloodHuntNetwork.Message(sender, "retry");
                return;
            }
            if (type < 0 || type >= HuntDefinition.All.Length || type > unlocked ||
                !Guid.TryParseExact(attempt, "N", out _) ||
                !player.GetBool(VampireNetwork.VampireKey) || player.GetBool(ZDOVars.s_dead)) return;

            var altar = ZDOMan.instance.GetZDO(altarId);
            if (altar == null || altar.GetPrefab() != BloodAltar.PrefabName.GetStableHashCode() ||
                Vector3.Distance(altar.GetPosition(), player.GetPosition()) >
                Plugin.Instance.AltarSettings.Current.InteractionDistanceM + 0.5f) return;
            var instance = ZNetScene.instance.FindInstance(player);
            if (instance != null && !BloodAltarAccess.Check(instance.GetComponent<Player>(), altar.GetPosition())) return;

            if (NextAssignment.TryGetValue(hunter, out float next) && Time.unscaledTime < next)
            {
                BloodHuntNetwork.Message(sender, "retry");
                return;
            }
            NextAssignment[hunter] = Time.unscaledTime + 2f;

            var definition = HuntDefinition.All[type];
            if (ZNetScene.instance.GetPrefab(definition.Prefab)?.GetComponent<ZNetView>() == null ||
                ZNetScene.instance.GetPrefab(definition.Essence) == null)
            {
                BloodHuntNetwork.Message(sender, "prefab");
                return;
            }
            if (!BloodHuntTerrain.FindCenter(definition, out var center))
            {
                BloodHuntNetwork.Message(sender, "no_site");
                return;
            }
            var state = new HuntSnapshot
            {
                Id = attempt, World = ZNet.instance.GetWorldUID(), Type = type,
                Center = center, Remaining = definition.Seconds, Phase = HuntPhase.Assigned
            };
            Rounds[hunter] = new HuntRound { Hunter = hunter, State = state, AwaitingPayment = true };
            Save();
            BloodHuntNetwork.RequestPayment(sender, state);
        }

        internal static void ConfirmPayment(long sender, string attempt, bool paid)
        {
            if (!Load() || !TryPlayer(sender, out _, out long hunter) ||
                !Rounds.TryGetValue(hunter, out var round) || !round.AwaitingPayment ||
                round.State.Id != attempt) return;

            if (!paid)
            {
                Rounds.Remove(hunter);
                Save();
                return;
            }

            round.AwaitingPayment = false;
            Save();
            BloodHuntNetwork.Snapshot(sender, round.State);
            BloodHuntNetwork.Message(sender, "assigned");
        }

        internal static void Sync(long sender, string receipt)
        {
            if (!Load() || !TryPlayer(sender, out _, out long hunter)) return;
            Rounds.TryGetValue(hunter, out var round);
            if (round?.AwaitingPayment == true)
            {
                BloodHuntNetwork.RequestPayment(sender, round.State);
                return;
            }
            if (round != null && round.State.Phase == HuntPhase.Finished && round.State.Id == receipt && !round.Claimed)
            {
                round.Claimed = true;
                Save();
            }
            BloodHuntNetwork.Snapshot(sender, round == null || round.Claimed ? null : round.State);
        }

        internal static void RequestTrail(long sender, string attempt, int offset)
        {
            if (!Load() || !TryPlayer(sender, out _, out long hunter) ||
                !Rounds.TryGetValue(hunter, out var round) ||
                round.State.Phase != HuntPhase.Active || round.State.Id != attempt ||
                offset < 0 || offset >= round.DeferredTrail.Count) return;
            BloodHuntNetwork.DeferredTrail(sender, attempt, round.DeferredTrail, offset);
        }

        private static bool CanStart(ZDO player, HuntSnapshot state)
            => player.GetBool(VampireNetwork.VampireKey) && !player.GetBool(ZDOVars.s_dead) &&
                ZNetScene.instance.FindInstance(player)?.GetComponent<Player>()?.IsTeleporting() != true &&
                Utils.DistanceXZ(player.GetPosition(), state.Center) <= BloodHuntTerrain.Radius &&
                WithinNight() && !EnvMan.instance.IsTimeSkipping();

        private static void TryStart(HuntRound round)
        {
            var state = round.State;
            if (Time.unscaledTime < round.NextSpawnAt) return;
            long peer = FindHunterPeer(round.Hunter);
            if (peer == 0 || !TryPlayer(peer, out var player, out _) || !CanStart(player, state)) return;

            round.NextSpawnAt = Time.unscaledTime + 2f;
            var definition = state.Definition;
            var view = ZNetScene.instance.GetPrefab(definition.Prefab)?.GetComponent<ZNetView>();
            if (view == null) return;
            var points = new List<Vector3>(definition.Count);
            if (!BloodHuntTerrain.SpawnPositions(definition, state.Center, points)) return;

            int hash = definition.Prefab.GetStableHashCode();
            bool startsAwake = !definition.Sea && view.GetComponent<MonsterAI>() != null;
            foreach (var position in points)
            {
                var target = ZDOMan.instance.CreateNewZDO(position, hash);
                target.SetPrefab(hash);
                target.Persistent = true;
                target.Type = view.m_type;
                target.Distant = view.m_distant;
                target.SetRotation(Quaternion.Euler(0, UnityEngine.Random.Range(0f, 360f), 0));
                target.Set(AttemptKey, state.Id);
                target.Set(HunterKey, round.Hunter);
                target.Set(SlotKey, round.Targets.Count);
                target.Set(TypeKey, state.Type);
                target.Set(EssenceOnClaimKey, true);
                target.Set(HomeKey, position);
                target.Set(CenterKey, state.Center);
                if (startsAwake) target.Set(ZDOVars.s_sleeping, false);
                if (!definition.Sea)
                    target.Set(BloodHuntMovement.RetreatKey, BloodHuntTerrain.Retreat(position, state.Center));
                round.Targets.Add(new HuntTarget { Id = target.m_uid });
            }
            state.EssenceOnClaim = true;
            state.Phase = HuntPhase.Active;
            Save();
            BloodHuntNetwork.Snapshot(peer, state);
        }

        private static void AdvanceRetreats(HuntRound round)
        {
            foreach (var target in round.Targets)
            {
                if (target.Killed || target.Id == ZDOID.None) continue;
                var data = ZDOMan.instance.GetZDO(target.Id);
                if (data == null || !data.Persistent || data.GetString(AttemptKey) != round.State.Id) continue;

                var position = data.GetPosition();
                if (!data.GetVec3(BloodHuntMovement.RetreatKey, out var retreat))
                {
                    // Set a new goal for hunts saved before longer retreats were introduced.
                    retreat = BloodHuntTerrain.Retreat(position, round.State.Center);
                    data.Set(BloodHuntMovement.RetreatKey, retreat);
                }

                var direction = retreat - position;
                direction.y = 0f;
                float distance = direction.magnitude;
                bool arrived = data.GetBool(BloodHuntMovement.ArrivedKey) || distance <= BloodHuntMovement.ArrivalDistance;
                var ahead = arrived ? position : position + direction * (Mathf.Min(RetreatStepLength, distance) / distance);
                if (NeedsLiveMovement(position, ahead))
                {
                    if (data.GetBool(BloodHuntMovement.VirtualKey)) data.Set(BloodHuntMovement.VirtualKey, false);
                    continue;
                }
                if (arrived || !TryVirtualStep(position, retreat, ahead, out var next)) continue;

                data.SetOwner(ZNet.GetUID());
                data.Set(BloodHuntMovement.VirtualKey, true);
                data.Set(BloodHuntMovement.AlignGroundKey, true);
                data.SetPosition(next);
                var instance = ZNetScene.instance.FindInstance(data);
                if (instance != null)
                {
                    // A scene can still hold an instance at the edge of its simulation area.
                    var body = instance.GetComponent<Rigidbody>();
                    if (body != null) body.position = next;
                    instance.transform.position = next;
                }
                if (Utils.DistanceXZ(next, retreat) <= BloodHuntMovement.ArrivalDistance)
                    data.Set(BloodHuntMovement.ArrivedKey, true);
                round.DeferredTrail.Add(new HuntTrailPoint(next));
            }
        }

        private static bool TryVirtualStep(Vector3 from, Vector3 retreat, Vector3 ahead, out Vector3 next)
        {
            if (BloodHuntTerrain.RetreatStep(from, ahead, out next)) return true;
            Vector3 direction = ahead - from;
            float heading = Mathf.Atan2(direction.z, direction.x);
            float length = Utils.DistanceXZ(from, ahead);
            float remaining = Utils.DistanceXZ(from, retreat);
            for (int i = 0; i < 4; i++)
            {
                float angle = heading + (i % 2 == 0 ? 1f : -1f) * (1 + i / 2) * 0.6f;
                var candidate = from + BloodHuntTerrain.Direction(angle) * length;
                if (Utils.DistanceXZ(candidate, retreat) < remaining - 0.5f &&
                    BloodHuntTerrain.RetreatStep(from, candidate, out next)) return true;
            }
            return false;
        }

        private static bool NeedsLiveMovement(Vector3 from, Vector3 to)
        {
            if (Player.m_localPlayer != null && NeedsLiveMovementNear(from, to, ZNet.instance.GetReferencePosition()))
                return true;
            foreach (var peer in ZNet.instance.GetPeers())
                if (peer.IsReady() && NeedsLiveMovementNear(from, to, peer.GetRefPos()))
                    return true;
            return false;
        }

        private static bool NeedsLiveMovementNear(Vector3 from, Vector3 to, Vector3 viewer)
            => Utils.DistanceXZ(from, viewer) < VisibleHandoffDistance ||
                (ZNetScene.InActiveArea(from, viewer) && ZNetScene.InActiveArea(to, viewer));

        private static void Finish(HuntRound round)
        {
            round.State.Phase = HuntPhase.Finished;
            round.State.Remaining = 0f;
            round.DeferredTrail.Clear();
            RemoveTargets(round);
            Save();
            long peer = FindHunterPeer(round.Hunter);
            if (peer != 0) BloodHuntNetwork.Snapshot(peer, round.State);
        }

        private static bool RemoveTargets(HuntRound round)
        {
            bool removed = true;
            foreach (var target in round.Targets)
            {
                if (target.Id == ZDOID.None) continue;
                var data = ZDOMan.instance.GetZDO(target.Id);
                if (data == null || data.GetString(AttemptKey) != round.State.Id)
                {
                    target.Id = ZDOID.None;
                    continue;
                }
                data.SetOwner(ZNet.GetUID());
                StopSavingTarget(data);
                ZDOMan.instance.DestroyZDO(data);
                removed = false;
            }
            return removed;
        }

        internal static void Death(long sender, ZDOID id, string attempt)
        {
            if (!TryTarget(sender, id, attempt, out var round, out var target) || target.Killed) return;
            target.Killed = true;
            StopSavingTarget(ZDOMan.instance.GetZDO(id));
            round.State.Kills++;
            Save();
        }

        internal static void StopSavingTarget(ZDO data)
        {
            // Vanilla queues ZDO destruction. A save in that window must omit the target.
            ZDOMan.instance.SetDirtySector(data);
            data.Persistent = false;
        }

        internal static void Track(long sender, ZDOID id, string attempt, Vector3 surface)
        {
            if (!TryTarget(sender, id, attempt, out var round, out var target) || target.Killed ||
                round.State.Definition.Sea) return;
            var data = ZDOMan.instance.GetZDO(id);
            if (!(Vector3.Distance(surface, data.GetPosition()) < 50f)) return;
            long peer = FindHunterPeer(round.Hunter);
            if (peer != 0) BloodHuntNetwork.TrackToHunter(peer, attempt, surface);
        }

        private static bool TryTarget(long sender, ZDOID id, string attempt, out HuntRound round, out HuntTarget target)
        {
            round = null;
            target = null;
            if (!Load()) return false;
            var data = ZDOMan.instance.GetZDO(id);
            if (data == null || data.GetOwner() != sender || data.GetString(AttemptKey) != attempt ||
                !Rounds.TryGetValue(data.GetLong(HunterKey), out round) || round.State.Id != attempt ||
                round.State.Phase != HuntPhase.Active) return false;
            int slot = data.GetInt(SlotKey, -1);
            if (slot < 0 || slot >= round.Targets.Count || round.Targets[slot].Id != id) return false;
            target = round.Targets[slot];
            return true;
        }

        private static bool TryPlayer(long sender, out ZDO player, out long hunter)
        {
            ZDOID id = sender == ZNet.GetUID() ? Player.m_localPlayer?.GetZDOID() ?? ZDOID.None :
                ZNet.instance.GetPeer(sender)?.m_characterID ?? ZDOID.None;
            player = ZDOMan.instance.GetZDO(id);
            hunter = player?.GetLong(ZDOVars.s_playerID) ?? 0L;
            return hunter != 0 && player.GetOwner() == sender;
        }

        private static long FindHunterPeer(long hunter)
        {
            if (Player.m_localPlayer?.GetPlayerID() == hunter) return ZNet.GetUID();
            foreach (var peer in ZNet.instance.GetPeers())
                if (peer.IsReady() && TryPlayer(peer.m_uid, out _, out long playerId) && playerId == hunter)
                    return peer.m_uid;
            return 0L;
        }

        private static bool WithinNight()
        {
            if (EnvMan.instance == null) return false;
            double fraction = ZNet.instance.GetTimeSeconds() % EnvMan.instance.m_dayLengthSec / EnvMan.instance.m_dayLengthSec;
            return fraction < 0.15 || fraction >= 0.85;
        }

        private static void KeepNight()
        {
            if (EnvMan.instance == null) return;
            double day = EnvMan.instance.m_dayLengthSec;
            double time = ZNet.instance.GetTimeSeconds();
            double fraction = time % day / day;
            // Keep the clock on the same calendar night, ahead of the dawn transition.
            if (fraction >= 0.125 && fraction < 0.85)
                ZNet.instance.SetNetTime(time - (fraction - 0.085) * day);
        }
    }
}
