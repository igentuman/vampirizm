using HarmonyLib;
using Vampirizm.Networking;

namespace Vampirizm.Patches
{
    [HarmonyPatch(typeof(Character), nameof(Character.ApplyDamage))]
    internal static class MobDamagePatches
    {
        private const float LifetimeDamageLimit = 1.5f;

        private static void Prefix(Character __instance, ZNetView ___m_nview, out float __state)
        {
            __state = 0f;
            if (__instance.IsPlayer() || __instance.IsBoss() ||
                ___m_nview == null || !___m_nview.IsValid() || !___m_nview.IsOwner()) return;

            __state = __instance.GetHealth();
        }

        [HarmonyPriority(Priority.First)]
        private static void Postfix(Character __instance, ZNetView ___m_nview, float __state)
        {
            if (__state <= 0f || ___m_nview == null || !___m_nview.IsValid() || !___m_nview.IsOwner() ||
                __instance.IsBoss()) return;

            float health = __instance.GetHealth();
            float damage = __state - health;
            if (damage <= 0f) return;

            ZDO zdo = ___m_nview.GetZDO();
            float hpLost = zdo.GetFloat(VampireNetwork.HpLostKey) + damage;
            zdo.Set(VampireNetwork.HpLostKey, hpLost);
            if (health > 0f && hpLost > __instance.GetMaxHealth() * LifetimeDamageLimit)
                __instance.SetHealth(0f);
        }
    }
}
