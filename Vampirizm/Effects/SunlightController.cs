using HarmonyLib;
using UnityEngine;
using Vampirizm.Configuration;
using Vampirizm.Core;

namespace Vampirizm.Effects
{
    internal sealed class SunlightController
    {
        // The server sends its clock every two seconds, independently of SleepStop.
        private const double WakeTimeSyncGraceSeconds = 3.0;

        private static readonly AccessTools.FieldRef<Player, bool> UnderRoof =
            AccessTools.FieldRefAccess<Player, bool>("m_underRoof");

        private readonly SunExposure _exposure = new SunExposure();

        internal bool Exposed => _exposure.Exposed;

        internal static bool IsSheltered(Player player) => player.InInterior() || UnderRoof(player);

        internal void Tick(Player player, float dt)
        {
            var settings = Plugin.Instance.Settings;
            float intensity = Intensity(player, settings);
            bool exposed = intensity > 0f && SunExposure.IsExposed(IsBurningDay(player, settings), IsSheltered(player), SlimeProtection.IsActive(player));
            switch (_exposure.Update(exposed, dt, settings.SunWarning.Value, settings.SunInterval.Value))
            {
                case SunEvent.Warning:
                    player.Message(MessageHud.MessageType.Center, "$vampirizm_sun_warning");
                    break;
                case SunEvent.Damage:
                    float damage = intensity * SunExposure.TickDamage(settings.SunDamage.Value, settings.SunDamageFraction.Value, player.GetMaxHealth());
                    damage *= 1f - (VampireController.Local?.EssenceBonus(BloodEssenceKind.Ulv, 0.02f) ?? 0f);
                    if (damage <= 0f) break;
                    var hit = new HitData();
                    hit.m_damage.m_damage = damage;
                    hit.m_hitType = HitData.HitType.Burning;
                    hit.m_point = player.GetCenterPoint();
                    hit.m_dir = Vector3.down;
                    player.Damage(hit);
                    break;
            }
        }

        internal void Reset() => _exposure.Reset();

        private static bool IsBurningDay(Player player, VampireConfig settings)
        {
            EnvMan env = EnvMan.instance;
            if (env == null || !EnvMan.IsDay()) return false;
            float dayFraction = env.GetDayFraction();
            ZNet network = ZNet.instance;
            if (network != null)
            {
                // Daylight uses a smoothed clock that can lag behind the sleep skip.
                double now = network.GetTimeSeconds();
                if (SleepRules.HasReachedDusk(now, env.m_dayLengthSec)) return false;
                if (!network.IsServer() && SleepRules.IsDuskWake(dayFraction))
                {
                    double elapsedSinceWake = now - player.m_wakeupTime;
                    if (elapsedSinceWake >= 0 && elapsedSinceWake < WakeTimeSyncGraceSeconds) return false;
                }
            }
            return !SunExposure.IsTwilight(dayFraction, settings.SunTwilight.Value, env.m_dayLengthSec);
        }

        private static float Intensity(Player player, VampireConfig settings)
        {
            EnvSetup environment = EnvMan.instance != null ? EnvMan.instance.GetCurrentEnvironment() : null;
            return SunExposure.Intensity(SunExposure.IsThunderstorm(environment?.m_name), EnvMan.IsWet(),
                settings.ThunderstormSunMultiplier.Value, settings.RainSunMultiplier.Value,
                BiomeMultiplier(player.GetCurrentBiome(), settings));
        }

        private static float BiomeMultiplier(Heightmap.Biome biome, VampireConfig settings)
        {
            switch (biome)
            {
                case Heightmap.Biome.Swamp: return settings.SwampSunMultiplier.Value;
                case Heightmap.Biome.Mistlands: return settings.MistlandsSunMultiplier.Value;
                case Heightmap.Biome.AshLands: return settings.AshlandsSunMultiplier.Value;
                default: return 1f;
            }
        }
    }
}
