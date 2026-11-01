using System;

namespace Vampirizm.Core
{
    public static class SleepRules
    {
        public const float MorningFraction = 0.15f;
        public const float NightFraction = 0.75f;
        public const float DuskFraction = 0.76f;

        public static bool IsDaySleep(float dayFraction)
            => dayFraction >= MorningFraction && dayFraction < NightFraction;
        public static bool IsDuskWake(float dayFraction) => dayFraction >= 0.5f;

        public static double DuskTime(double now, double dayLength)
        {
            if (!(dayLength > 0) || double.IsNaN(now) || double.IsInfinity(now)) return now;
            double dusk = (Math.Floor(now / dayLength) + DuskFraction) * dayLength;
            return dusk > now ? dusk : dusk + dayLength;
        }
    }
}
