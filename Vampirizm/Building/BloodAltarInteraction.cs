using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Vampirizm.Core;
using Vampirizm.Feeding;
using Vampirizm.Networking;

namespace Vampirizm.Building
{
    internal sealed class BloodAltarInteraction : MonoBehaviour, Hoverable, Interactable
    {
        internal const string StateKey = "com.igentuman.vampirizm.altar.v1";
        internal const string Rpc = "Vampirizm_AltarV1";
        internal const string RecoveryPrefab = "vampirizm_altar_recovery";
        internal static readonly List<BloodAltarInteraction> Instances = new List<BloodAltarInteraction>();
        internal ZNetView View { get; private set; }
        internal bool Recovery => Utils.GetPrefabName(gameObject) == RecoveryPrefab;
        private string _raw;
        private BloodAltarState _state;
        private bool _corrupt;
        private float _retryAt;
        private readonly Dictionary<ZDOID, long> _armed = new Dictionary<ZDOID, long>();
        private ItemDrop.ItemData _pendingItem;
        private string _pendingOperation;
        private bool _transferred;
        internal BloodAltarState State
        {
            get
            {
                if (View == null || !View.IsValid()) return null;
                string raw = View.GetZDO().GetString(StateKey);
                if (_raw == raw) return _state;
                _raw = raw;
                try { _state = BloodAltarState.Read(raw); _corrupt = false; }
                catch (Exception ex) { _state = null; _corrupt = true; Plugin.Warn("Blood altar record preserved: " + ex.Message); }
                return _state;
            }
        }
        private void Awake()
        {
            View = GetComponent<ZNetView>();
            if (View == null || View.GetZDO() == null) return; // hammer preview / prefab
            Instances.Add(this);
            View.Register<ZPackage>(Rpc, (sender, package) =>
            {
                try { if (package.Size() <= 32768) Receive(sender, package); }
                catch (Exception ex) { Plugin.Warn("Rejected altar message: " + ex.Message); }
            });
        }
        private void OnDestroy() { Instances.Remove(this); }
        internal void Write(BloodAltarState state)
        {
            if (!View.IsOwner()) return;
            View.GetZDO().Set(StateKey, state?.Serialize() ?? "");
            _retryAt = 0;
        }
        private void Send(long peer, string kind, BloodAltarState state, bool success = true)
        {
            var p = new ZPackage(); p.Write(kind); p.Write(state.Serialize()); p.Write(success);
            View.InvokeRPC(peer, Rpc, p);
        }
        internal static Player Recipient(long id) => Player.GetAllPlayers().FirstOrDefault(p => p.GetPlayerID() == id);
        private bool Authenticate(long sender, Player player)
        {
            var view = player != null ? player.GetComponent<ZNetView>() : null;
            return view != null && view.IsValid() && view.GetZDO().GetOwner() == sender;
        }
        internal bool CanInteract(Player player)
        {
            if (player == null || player.IsDead() || player.IsTeleporting() || !VampireNetwork.IsVampire(player)) return false;
            float range = Plugin.Instance.AltarSettings.Current.InteractionDistanceM;
            return (player.transform.position - transform.position).sqrMagnitude <= range * range && BloodAltarAccess.Check(player, transform.position);
        }
        internal static string Text(string key, params string[] args) => global::Localization.instance.Localize("$vampirizm_altar_" + key, args);
        internal static string RewardText(BloodAltarState state) => Text("stat_" + state.Stat, state.Reward.ToString("0.##"));
        private static void Message(Player player, string key, params string[] args) => player?.Message(MessageHud.MessageType.Center, Text(key, args));
        public float GetHoverOffset() => 1.1f;
        public string GetHoverName() => "$piece_vampirizm_blood_altar";
        public string GetHoverText()
        {
            var s = State;
            if (_corrupt) return Text("protected");
            string stage = s == null ? "ready" : s.Stage == SacrificeStage.AwaitingGold || s.Stage == SacrificeStage.Preparing ? "gold" : s.Stage == SacrificeStage.AwaitingBlood ? "blood" : s.Stage == SacrificeStage.Refunding ? "returning" : "accepted";
            string text = "$piece_vampirizm_blood_altar\n" + Text(stage);
            if (s != null)
            {
                text += "\n" + Text("preview", s.RecipientName, s.Count.ToString(), ItemName(s.Trophy), RewardText(s));
                text += "\n" + Text("paid", s.GoldPaid.ToString(), s.GoldRequired.ToString());
                if (s.Stage == SacrificeStage.AwaitingBlood) text += "\n" + Text("donor_hint", Plugin.Instance.AltarSettings.Current.BloodSacrifice.RadiusM.ToString("0.##"));
                if (!s.Committed && s.Operation == null) text += "\n[<color=yellow>Shift + $KEY_Use</color>] " + Text("cancel");
            }
            else text += "\n" + Text("instructions");
            if (Player.m_localPlayer != null && VampireNetwork.IsVampire(Player.m_localPlayer))
                text += "\n[<color=yellow>$KEY_Use</color>] $vampirizm_hunt_open";
            return global::Localization.instance.Localize(text);
        }
        private static string ItemName(string id) => ObjectDB.instance?.GetItemPrefab(id)?.GetComponent<ItemDrop>()?.m_itemData.m_shared.m_name ?? id;
        public bool Interact(Humanoid user, bool hold, bool alt)
        {
            if (hold || !(user is Player player)) return false;
            var s = State;
            if (alt && s != null && !s.Committed && s.Operation == null && s.Recipient == player.GetPlayerID() && CanInteract(player))
            {
                Request("cancel", player, null, 0);
                return true;
            }
            if (!alt && player == Player.m_localPlayer && CanInteract(player))
                Hunts.BloodHuntMenu.Open(this);
            else player.Message(MessageHud.MessageType.Center, GetHoverText());
            return true;
        }
        public bool UseItem(Humanoid user, ItemDrop.ItemData item)
        {
            if (!(user is Player player) || player != Player.m_localPlayer || item?.m_dropPrefab == null) return false;
            var controller = VampireController.Local;
            if (controller == null || !controller.CanChange || !controller.IsActiveVampire || !CanInteract(player)) { Message(player, "vampire_only"); return true; }
            var s = State;
            if (_corrupt) { Message(player, "protected"); return true; }
            if (!Plugin.Instance.AltarSettings.Current.Enabled) { Message(player, "disabled"); return true; }
            if (s != null && s.Recipient != player.GetPlayerID()) { Message(player, "same_player"); return true; }
            if (s != null && (s.Operation != null || s.Stage != SacrificeStage.AwaitingGold)) { Message(player, "busy"); return true; }
            string id = Utils.GetPrefabName(item.m_dropPrefab);
            if (s == null)
            {
                var config = Plugin.Instance.AltarSettings;
                if (!config.IsRecipeAvailable(id)) { Message(player, "wrong_trophy"); return true; }
                if (controller.State.Sacrifices.ActiveRitual != null) { Message(player, "reservation"); return true; }
                int fits = BloodAltarRules.Allowance(controller.State.Sacrifices, config.Current, id);
                if (item.m_stack < 1 || item.m_stack > fits) { Message(player, "limit", fits.ToString()); return true; }
                Request("offer", player, item, item.m_stack);
            }
            else
            {
                if (id != s.Currency) { Message(player, "coins"); return true; }
                Request("gold", player, item, BloodAltarRules.Payment(item.m_stack, s.GoldPaid, s.GoldRequired));
            }
            return true;
        }
        private void Request(string kind, Player player, ItemDrop.ItemData item, int count)
        {
            var package = new ZPackage(); package.Write(kind); package.Write(player.GetZDOID());
            var current = State;
            package.Write(current?.Revision ?? -1); package.Write(current?.RitualId ?? "");
            _pendingOperation = Guid.NewGuid().ToString("N"); _pendingItem = item;
            package.Write(_pendingOperation); package.Write(item?.m_dropPrefab != null ? Utils.GetPrefabName(item.m_dropPrefab) : ""); package.Write(count);
            View.InvokeRPC(Rpc, package);
        }
        private void Receive(long sender, ZPackage package)
        {
            string kind = package.ReadString();
            if (kind == "offer" || kind == "gold" || kind == "cancel") { OnRequest(sender, kind, package); return; }
            if (kind == "death") { OnDeathProof(sender, package); return; }
            var snapshot = BloodAltarState.Read(package.ReadString());
            bool success = package.ReadBool();
            if (snapshot == null) return;
            if (kind == "consume" || kind == "grant" || kind == "refund" || kind == "finish")
            {
                if (View.GetZDO().GetOwner() != sender) return;
                var published = State;
                if (published == null || published.RitualId != snapshot.RitualId || published.Revision != snapshot.Revision || published.Stage != snapshot.Stage) return;
                if (!Recovery && snapshot.AltarId != View.GetZDO().m_uid.ToString()) return;
                BloodAltarNetwork.OnPlayerOperation(this, kind, snapshot, _pendingOperation == snapshot.Operation ? _pendingItem : null);
                return;
            }
            if (!View.IsOwner()) return;
            var current = State;
            var player = Recipient(snapshot.Recipient);
            if (current == null || !Authenticate(sender, player) || current.RitualId != snapshot.RitualId || current.Revision != snapshot.Revision || current.Operation != snapshot.Operation) return;
            if (kind == "consumed")
            {
                if (!BloodAltarTransaction.ConfirmConsumption(current, snapshot.Operation, snapshot.Revision, success, Recovery, out bool clear)) return;
                if (clear)
                {
                    Write(null);
                    if (Recovery) ZNetScene.instance.Destroy(gameObject);
                    return;
                }
                Write(current); ArmDonors();
            }
            else if (kind == "delivered" && success && BloodAltarTransaction.AcknowledgeDelivery(current, snapshot.Revision))
                Write(current);
            else if (kind == "finished" && success && current.Stage == SacrificeStage.Complete && PresentationFinished(current))
            {
                Write(null);
                if (Recovery) ZNetScene.instance.Destroy(gameObject);
            }
        }
        internal void Reply(string kind, BloodAltarState state, bool success) => Send(View.GetZDO().GetOwner(), kind, state, success);
        private void OnRequest(long sender, string kind, ZPackage package)
        {
            if (!View.IsOwner() || Recovery) return;
            var id = package.ReadZDOID(); int revision = package.ReadInt(); string ritual = package.ReadString(); string operation = package.ReadString(); string trophy = package.ReadString(); int count = package.ReadInt();
            var obj = ZNetScene.instance.FindInstance(id); var player = obj != null ? obj.GetComponent<Player>() : null;
            var s = State;
            if (_corrupt || !Authenticate(sender, player) || !CanInteract(player) || !BloodAltarRules.MatchesRequest(s, ritual, revision) || !Guid.TryParseExact(operation, "N", out _)) return;
            if (kind == "offer")
            {
                var settings = Plugin.Instance.AltarSettings;
                if (s != null || !settings.Current.Enabled || !settings.IsRecipeAvailable(trophy) || count < 1 || count > settings.Current.MaxTrophiesPerBatch) return;
                var recipe = settings.Current.Recipes[trophy];
                s = new BloodAltarState
                {
                    RitualId = Guid.NewGuid().ToString("N"), WorldId = ZNet.instance.GetWorldUID(), AltarId = View.GetZDO().m_uid.ToString(), Recipient = player.GetPlayerID(), RecipientName = player.GetPlayerName(),
                    Trophy = trophy, CountKey = recipe.CountKey ?? trophy, Count = count, Currency = settings.Current.CurrencyPrefab,
                    GoldRequired = checked(recipe.GoldPerTrophy * count), Stat = recipe.Reward.Stat, Reward = recipe.Reward.PerTrophy * count,
                    ConfigurationRevision = settings.Revision, Stage = SacrificeStage.Preparing, Operation = operation,
                    Ritual = settings.Current.Ritual
                };
                Write(s);
            }
            else
            {
                if (s == null || s.Recipient != player.GetPlayerID() || s.Committed || s.Operation != null) return;
                if (kind == "cancel") { if (BloodAltarTransaction.BeginRefund(s)) Write(s); return; }
                if (s.Stage != SacrificeStage.AwaitingGold || trophy != s.Currency || count < 1 || count > s.GoldRequired - s.GoldPaid) return;
                if (!BloodAltarTransaction.BeginPayment(s, operation, count)) return;
                Write(s);
            }
            TickOwner();
        }
        private void Update()
        {
            var s = State;
            if (s != null && s.Committed && s.Victim != null) BloodAltarRitualEffect.Observe(this, s);
            if (View == null || !View.IsValid() || !View.IsOwner()) return;
            if (s?.Stage == SacrificeStage.AwaitingBlood) ArmDonors();
            if (Time.unscaledTime < _retryAt) return;
            _retryAt = Time.unscaledTime + 1f;
            TickOwner();
        }
        private void TickOwner()
        {
            var s = State;
            if (s == null || _corrupt) return;
            var player = Recipient(s.Recipient);
            var pv = player != null ? player.GetComponent<ZNetView>() : null;
            if (pv == null || !pv.IsValid()) return; // pause while absent
            if (s.Stage == SacrificeStage.RitualPlaying)
            {
                if (ZNet.instance.GetTimeSeconds() - s.StartedAt < s.Ritual.StrikeAt) return;
                if (!BloodAltarTransaction.BeginRewardDelivery(s, ZNet.instance.GetTimeSeconds())) return;
                Write(s);
            }
            if (s.Stage == SacrificeStage.Complete && !PresentationFinished(s)) return;
            string action = s.Operation != null ? "consume" : s.Stage == SacrificeStage.RewardPending ? "grant" : s.Stage == SacrificeStage.Refunding ? "refund" : s.Stage == SacrificeStage.Complete ? "finish" : null;
            if (action != null) Send(pv.GetZDO().GetOwner(), action, s);
        }
        private static bool PresentationFinished(BloodAltarState s)
            => s.Victim == null || ZNet.instance.GetTimeSeconds() - s.StartedAt >= s.Ritual.Duration;
        private void ArmDonors()
        {
            var s = State;
            if (s?.Stage != SacrificeStage.AwaitingBlood) return;
            var policy = Plugin.Instance.AltarSettings.Current.BloodSacrifice;
            foreach (var donor in Character.GetAllCharacters())
            {
                if (!DonorRegistry.IsEligibleDonor(donor, policy.AllowTamed) ||
                    (donor.transform.position - transform.position).sqrMagnitude > policy.RadiusM * policy.RadiusM) continue;
                var view = donor.GetComponent<ZNetView>();
                if (view != null && view.IsValid()) _armed[view.GetZDO().m_uid] = view.GetZDO().GetOwner();
            }
        }
        internal void ReportDeath(ZDOID victim, Player killer, Vector3 point)
        {
            var s = State;
            if (s == null) return;
            var package = new ZPackage(); package.Write("death"); package.Write(s.RitualId); package.Write(victim); package.Write(killer.GetZDOID()); package.Write(point);
            View.InvokeRPC(Rpc, package);
        }
        private void OnDeathProof(long sender, ZPackage p)
        {
            if (!View.IsOwner()) return;
            string ritual = p.ReadString(); var victim = p.ReadZDOID(); var killerId = p.ReadZDOID(); var point = p.ReadVector3();
            var s = State;
            if (s == null || s.RitualId != ritual || !_armed.TryGetValue(victim, out long owner) || owner != sender) return;
            var obj = ZNetScene.instance.FindInstance(killerId); var killer = obj != null ? obj.GetComponent<Player>() : null;
            if (killer == null || !CanInteract(killer) || !BloodAltarRules.CanSacrifice(s, killer.GetPlayerID(), (point - transform.position).sqrMagnitude, Plugin.Instance.AltarSettings.Current.BloodSacrifice.RadiusM)) return;
            if (!BloodAltarTransaction.CommitDeath(s, victim.ToString(), ZNet.instance.GetTimeSeconds())) return;
            Write(s); _armed.Clear();
        }
        internal bool TransferRecovery()
        {
            if (_transferred || View == null || !View.IsValid() || !View.IsOwner()) return true;
            var s = State;
            if (s == null && !_corrupt) return true;
            var prefab = ZNetScene.instance.GetPrefab(RecoveryPrefab);
            if (prefab == null) return false;
            var recovery = Instantiate(prefab, transform.position, Quaternion.identity).GetComponent<BloodAltarInteraction>();
            if (recovery?.View == null || !recovery.View.IsValid()) return false;
            if (s != null && !s.Committed && s.Operation == null) BloodAltarTransaction.BeginRefund(s);
            recovery.View.GetZDO().Set(StateKey, s?.Serialize() ?? _raw);
            recovery.View.GetZDO().Set("vampirizm_altar_recovery", true);
            _transferred = true;
            return true;
        }
    }
}
