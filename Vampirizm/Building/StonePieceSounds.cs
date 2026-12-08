using Jotunn.Managers;

namespace Vampirizm.Building
{
    internal static class StonePieceSounds
    {
        internal static void Apply(Piece piece, WearNTear wear)
        {
            SetSound(piece.m_placeEffect, "sfx_build_hammer_stone");
            SetSound(wear.m_destroyedEffect, "sfx_rock_wall_crumble");
        }

        private static void SetSound(EffectList effects, string prefabName)
        {
            var sound = PrefabManager.Instance.GetPrefab(prefabName);
            if (sound == null)
            {
                Plugin.Warn($"Could not find building sound {prefabName}.");
                return;
            }

            effects.m_effectPrefabs = new[] { new EffectList.EffectData { m_prefab = sound } };
        }
    }
}
