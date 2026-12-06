using System;
using Jotunn.Configs;
using Jotunn.Entities;
using Jotunn.Managers;
using UnityEngine;
using Vampirizm.Items;

namespace Vampirizm.Building
{
    internal static class BloodAltar
    {
        internal const string PrefabName = "blood_altar";

        internal static void Register() => PrefabManager.OnVanillaPrefabsAvailable += AddPiece;

        private static void AddPiece()
        {
            PrefabManager.OnVanillaPrefabsAvailable -= AddPiece;
            try
            {
                var custom = new CustomPiece(PrefabName, "piece_workbench", new PieceConfig
                {
                    Name = "$piece_vampirizm_blood_altar",
                    Description = "$piece_vampirizm_blood_altar_description",
                    PieceTable = "Hammer",
                    Category = "Crafting",
                    Icon = ItemVisuals.LoadIcon("blood_altar"),
                    Requirements = new[]
                    {
                        new RequirementConfig("Stone", 10, 0, true),
                        new RequirementConfig("Ruby", 5, 0, true),
                        new RequirementConfig("SurtlingCore", 4, 0, true),
                        new RequirementConfig(VampireRune.PrefabName, 1, 0, true)
                    }
                });
                GameObject prefab = custom.PiecePrefab;
                Piece piece = prefab.GetComponent<Piece>();
                piece.m_craftingStation = null;
                piece.m_comfort = 0;

                CraftingStation station = prefab.GetComponent<CraftingStation>();
                if (station != null)
                {
                    if (station.m_areaMarker != null && station.m_areaMarker != prefab)
                        UnityEngine.Object.DestroyImmediate(station.m_areaMarker);
                    UnityEngine.Object.DestroyImmediate(station);
                }
                foreach (CircleProjector marker in prefab.GetComponentsInChildren<CircleProjector>(true))
                    UnityEngine.Object.DestroyImmediate(marker);
                foreach (EffectArea area in prefab.GetComponentsInChildren<EffectArea>(true))
                    UnityEngine.Object.DestroyImmediate(area);
                foreach (Collider trigger in prefab.GetComponentsInChildren<Collider>(true))
                    if (trigger.isTrigger) UnityEngine.Object.DestroyImmediate(trigger);
                foreach (Transform child in prefab.GetComponentsInChildren<Transform>(true))
                    if (child != null && (child.name == "AreaMarker" || child.name == "InUse" || child.name == "HaveFire"))
                        UnityEngine.Object.DestroyImmediate(child.gameObject);
                BloodAltarModel.Build(prefab);
                prefab.AddComponent<BloodAltarInteraction>();
                BloodAltarEffects.Build(prefab);
                WearNTear wear = prefab.GetComponent<WearNTear>();
                wear.m_materialType = WearNTear.MaterialType.Stone;
                // The altar can rest on wooden floors without acting as structural support.
                wear.m_noSupportWear = false;
                wear.m_supports = false;
                wear.m_noRoofWear = false;
                wear.m_burnable = false;
                PieceManager.Instance.AddPiece(custom);
                var recovery = PrefabManager.Instance.CreateEmptyPrefab(BloodAltarInteraction.RecoveryPrefab, true);
                var view = recovery.GetComponent<ZNetView>();
                view.m_persistent = true;
                view.m_type = ZDO.ObjectType.Solid;
                recovery.AddComponent<BloodAltarInteraction>();
                PrefabManager.Instance.AddPrefab(new CustomPrefab(recovery, false));

            }
            catch (Exception exception)
            {
                Plugin.Warn($"Could not register blood altar: {exception}");
            }
        }
    }
}
