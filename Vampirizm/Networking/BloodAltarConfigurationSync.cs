using System;
using System.Collections;
using HarmonyLib;
using Jotunn.Managers;
using Vampirizm.Configuration;

namespace Vampirizm.Networking
{
    internal static class BloodAltarConfigurationSync
    {
        internal static void Register()
        {
            var rpc = NetworkManager.Instance.AddRPC("Vampirizm_BloodAltarConfigV1", IgnoreUpload, Receive);
            SynchronizationManager.Instance.AddInitialSynchronization(rpc, () =>
            {
                var package = new ZPackage(); package.Write(Plugin.Instance.AltarSettings.Snapshot); return package;
            });
        }
        private static IEnumerator IgnoreUpload(long sender, ZPackage package) { yield break; }
        private static IEnumerator Receive(long sender, ZPackage package)
        {
            var net = ZNet.instance;
            var peer = net != null ? net.GetPeer(sender) : null;
            if (net == null || net.IsServer() || peer == null || !peer.m_server) yield break;
            try
            {
                if (package.Size() > BloodAltarConfigLoader.MaxYamlBytes + 16) throw new System.IO.InvalidDataException("Oversized server altar YAML.");
                Plugin.Instance.AltarSettings.ApplyServerSnapshot(package.ReadString());
            }
            catch (Exception ex)
            {
                Plugin.Warn("Server altar configuration rejected; disconnecting: " + ex.Message);
                Plugin.Instance.AltarSettings.RestoreLocal();
                ZNet.SetExternalError(ZNet.ConnectionStatus.ErrorVersion);
                net.Disconnect(peer);
            }
            yield break;
        }
    }
    [HarmonyPatch]
    internal static class BloodAltarConfigSessionPatches
    {
        [HarmonyPrefix, HarmonyPatch(typeof(ZNet), "Awake")]
        private static void Start() => Plugin.Instance?.AltarSettings?.RestoreLocal();
        [HarmonyPostfix, HarmonyPatch(typeof(ZNet), "OnDestroy")]
        private static void End() => Plugin.Instance?.AltarSettings?.RestoreLocal();
        [HarmonyPostfix, HarmonyPatch(typeof(ZNetScene), "Awake")]
        private static void Resolve() => Plugin.Instance?.AltarSettings?.ResolvePrefabs();
    }
}
