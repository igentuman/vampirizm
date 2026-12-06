using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using UnityEngine;

namespace Vampirizm.Hunts
{
    internal static class BloodHuntNetwork
    {
        private const string AssignRpc = "Vampirizm_HuntAssignWithPayment";
        private const string SyncRpc = "Vampirizm_HuntSync";
        private const string SnapshotRpc = "Vampirizm_HuntState";
        private const string MessageRpc = "Vampirizm_HuntMessage";
        private const string RequestPaymentRpc = "Vampirizm_HuntRequestAssignmentPayment";
        private const string ConfirmPaymentRpc = "Vampirizm_HuntAssignmentPaymentResult";
        private const string DeathRpc = "Vampirizm_HuntDeath";
        private const string TrackRpc = "Vampirizm_HuntTrack";
        private const string ShowTrackRpc = "Vampirizm_HuntShowTrack";
        private const string RequestTrailRpc = "Vampirizm_HuntRequestTrail";
        private const string DeferredTrailRpc = "Vampirizm_HuntDeferredTrail";
        internal const int TrailBatchSize = 128;

        internal static void Register()
        {
            var rpc = ZRoutedRpc.instance;
            rpc.Register<ZDOID, int, int, string>(AssignRpc, BloodHuntServer.Assign);
            rpc.Register<string>(SyncRpc, BloodHuntServer.Sync);
            rpc.Register<string, bool>(ConfirmPaymentRpc, BloodHuntServer.ConfirmPayment);
            rpc.Register<string>(RequestPaymentRpc, (sender, data) =>
            {
                if (!FromServer(sender) || data.Length > 4096) return;
                try { BloodHuntClient.PayForAssignment(JsonConvert.DeserializeObject<HuntSnapshot>(data)); }
                catch (JsonException exception) { Plugin.Warn("Invalid blood hunt payment request: " + exception.Message); }
            });
            rpc.Register<string, int>(RequestTrailRpc, BloodHuntServer.RequestTrail);
            rpc.Register<ZDOID, string>(DeathRpc, BloodHuntServer.Death);
            rpc.Register<ZDOID, string, Vector3>(TrackRpc, BloodHuntServer.Track);
            rpc.Register<string, bool>(SnapshotRpc, ReceiveSnapshot);
            rpc.Register<string>(MessageRpc, (sender, message) =>
            {
                if (FromServer(sender)) BloodHuntClient.Notify(message);
            });
            rpc.Register<string, Vector3>(ShowTrackRpc, (sender, attempt, surface) =>
            {
                if (FromServer(sender)) BloodHuntPresentation.Track(attempt, surface);
            });
            rpc.Register<string, ZPackage>(DeferredTrailRpc, (sender, attempt, points) =>
            {
                if (FromServer(sender)) BloodHuntPresentation.ReceiveTrail(attempt, points);
            });
        }

        internal static void Assign(ZDOID altar, int type, int unlocked, string attempt)
            => ZRoutedRpc.instance.InvokeRoutedRPC(AssignRpc, altar, type, unlocked, attempt);
        internal static void Sync(string receipt) => ZRoutedRpc.instance.InvokeRoutedRPC(SyncRpc, receipt ?? "");
        internal static void RequestPayment(long peer, HuntSnapshot state)
            => ZRoutedRpc.instance.InvokeRoutedRPC(peer, RequestPaymentRpc, JsonConvert.SerializeObject(state));
        internal static void ConfirmPayment(string attempt, bool paid)
            => ZRoutedRpc.instance.InvokeRoutedRPC(ConfirmPaymentRpc, attempt, paid);
        internal static void RequestTrail(string attempt, int offset)
            => ZRoutedRpc.instance.InvokeRoutedRPC(RequestTrailRpc, attempt, offset);
        internal static void Snapshot(long peer, HuntSnapshot state)
            => ZRoutedRpc.instance.InvokeRoutedRPC(peer, SnapshotRpc, state != null ? JsonConvert.SerializeObject(state) : "",
                Plugin.Instance.Settings.BloodHuntsEnabled.Value);
        internal static void Message(long peer, string key) => ZRoutedRpc.instance.InvokeRoutedRPC(peer, MessageRpc, key);
        internal static void Death(ZDO data) => ZRoutedRpc.instance.InvokeRoutedRPC(DeathRpc, data.m_uid, data.GetString(BloodHuntServer.AttemptKey));
        internal static void Track(ZDO data, Vector3 surface)
            => ZRoutedRpc.instance.InvokeRoutedRPC(TrackRpc, data.m_uid, data.GetString(BloodHuntServer.AttemptKey), surface);
        internal static void TrackToHunter(long peer, string attempt, Vector3 surface)
            => ZRoutedRpc.instance.InvokeRoutedRPC(peer, ShowTrackRpc, attempt, surface);

        internal static void DeferredTrail(long peer, string attempt, List<HuntTrailPoint> trail, int offset)
        {
            var points = new ZPackage();
            int count = Math.Min(TrailBatchSize, trail.Count - offset);
            points.Write(offset);
            points.Write(count);
            for (int i = offset; i < offset + count; i++)
            {
                points.Write(trail[i].X);
                points.Write(trail[i].Z);
            }
            ZRoutedRpc.instance.InvokeRoutedRPC(peer, DeferredTrailRpc, attempt, points);
        }

        private static bool FromServer(long sender)
        {
            var net = ZNet.instance;
            return net != null && sender == (net.IsServer() ? ZNet.GetUID() : net.GetServerPeer()?.m_uid);
        }

        private static void ReceiveSnapshot(long sender, string data, bool enabled)
        {
            if (!FromServer(sender) || data.Length > 4096) return;
            try { BloodHuntClient.Receive(data.Length == 0 ? null : JsonConvert.DeserializeObject<HuntSnapshot>(data), enabled); }
            catch (Exception exception) { Plugin.Warn("Invalid blood hunt snapshot: " + exception.Message); }
        }
    }
}
