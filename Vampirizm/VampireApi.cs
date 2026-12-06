using Vampirizm.Core;

namespace Vampirizm
{
    /// <summary>Changes vampirism for the local player. Call from Unity's main thread.</summary>
    public static class VampireApi
    {
        /// <summary>
        /// Turns the local player into a vampire, grants starting blood and clears their food.
        /// This is a direct conversion independent of rune and bite requirements.
        /// </summary>
        /// <returns>True if the player became a vampire, or false if already a vampire or unavailable.</returns>
        public static bool TryConvertToVampire(Player player)
            => GetLocalController(player)?.Convert() == true;

        /// <summary>
        /// Cures the local player's vampirism, resets their blood and ends active vampire abilities.
        /// Vampirism skill and permanent progression are retained.
        /// </summary>
        /// <returns>True if the player was cured, or false if already human or unavailable.</returns>
        public static bool TryCure(Player player)
            => GetLocalController(player)?.Cure() == true;

        private static VampireController GetLocalController(Player player)
            => Plugin.Instance != null && player != null && player == Player.m_localPlayer
                ? VampireController.Local
                : null;
    }
}
