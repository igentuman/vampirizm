using System.Linq;
using Vampirizm.Creatures;

namespace Vampirizm.Networking
{
    internal static class SerpentKingNetwork
    {
        private const string ClaimRpc = "Vampirizm_ClaimSerpentKing";
        private const string TransformRpc = "Vampirizm_TransformSerpentKing";

        internal static void Register()
        {
            ZRoutedRpc.instance.Register<ZDOID>(ClaimRpc, Claim);
            ZRoutedRpc.instance.Register<ZDOID>(TransformRpc, Transform);
        }

        internal static void Request(ZDOID id) => ZRoutedRpc.instance.InvokeRoutedRPC(ClaimRpc, id);

        private static void Claim(long sender, ZDOID id)
        {
            if (ZNet.instance == null || !ZNet.instance.IsServer() || ZoneSystem.instance == null) return;
            ZDO data = ZDOMan.instance.GetZDO(id);
            if (data == null || Hunts.BloodHuntServer.IsTarget(data) || data.GetOwner() != sender || data.GetPrefab() != "Serpent".GetStableHashCode() ||
                data.GetFloat(ZDOVars.s_health, 1f) <= 0f) return;
            if (ZoneSystem.instance.GetGlobalKey(SerpentHalloween.SpawnedKey, out string selected))
            {
                if (selected != id.ToString()) return;
            }
            else
            {
                var existing = ZDOExtraData.GetAllZDOIDsWithHash(ZDOExtraData.Type.Int,
                    SerpentHalloween.TransformedKey.GetStableHashCode())
                    .Select(ZDOMan.instance.GetZDO)
                    .FirstOrDefault(z => z != null && z.GetPrefab() == "Serpent".GetStableHashCode() &&
                        z.GetBool(SerpentHalloween.TransformedKey));
                if (existing != null)
                {
                    ZoneSystem.instance.SetGlobalKey(SerpentHalloween.SpawnedKey);
                    return;
                }
                ZoneSystem.instance.SetGlobalKey(SerpentHalloween.SpawnedKey + " " + id);
            }
            ZRoutedRpc.instance.InvokeRoutedRPC(sender, TransformRpc, id);
        }

        private static void Transform(long sender, ZDOID id)
        {
            var net = ZNet.instance;
            if (net == null) return;
            long server = net.IsServer() ? ZNet.GetUID() : net.GetServerPeer()?.m_uid ?? 0L;
            if (sender != server) return;
            ZNetScene.instance?.FindInstance(id)?.GetComponent<SerpentHydra>()?.Transform();
        }
    }
}
