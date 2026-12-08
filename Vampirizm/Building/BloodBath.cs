using System;
using Jotunn.Configs;
using Jotunn.Entities;
using Jotunn.Managers;
using UnityEngine;
using UnityEngine.Rendering;
using Vampirizm.Items;
using Object = UnityEngine.Object;

namespace Vampirizm.Building
{
    internal static class BloodBath
    {
        private const string PrefabName = "vampirizm_blood_bath";
        internal const string PieceName = "$piece_vampirizm_blood_bath";

        internal static void Register() => PrefabManager.OnVanillaPrefabsAvailable += AddPiece;

        private static void AddPiece()
        {
            PrefabManager.OnVanillaPrefabsAvailable -= AddPiece;
            try
            {
                var custom = new CustomPiece(PrefabName, "piece_bathtub", new PieceConfig
                {
                    Name = PieceName,
                    Description = PieceName + "_description",
                    PieceTable = "Hammer",
                    Category = "Furniture",
                    Icon = ItemVisuals.LoadIcon("blood_bath"),
                    Requirements = new[]
                    {
                        new RequirementConfig("BlackMarble", 20, 0, true),
                        new RequirementConfig("Sap", 5, 0, true),
                        new RequirementConfig("GiantBloodSack", 5, 0, true)
                    }
                });
                GameObject prefab = custom.PiecePrefab;
                var piece = prefab.GetComponent<Piece>();
                piece.m_comfort = 2;
                piece.m_comfortGroup = Piece.ComfortGroup.Leisure;
                piece.m_comfortObject = null;
                foreach (var seat in prefab.GetComponentsInChildren<Chair>(true))
                    seat.m_name = PieceName;

                BloodBathBasin.Build(prefab, piece);
                ApplyBlood(prefab);
                PieceManager.Instance.AddPiece(custom);
            }
            catch (Exception exception)
            {
                Plugin.Warn($"Could not set up Blood Bath: {exception}");
            }
        }

        private static void ApplyBlood(GameObject prefab)
        {
            // The hot tub uses a Smelter to fuel its effects. Move the bubbles and
            // bubbling audio out of the group that contains the fire and smoke.
            var smelter = prefab.GetComponent<Smelter>();
            Transform heatedEffects = smelter.m_enabledObject.transform;
            Transform bubbles = heatedEffects.Find("bubbles");
            bubbles.SetParent(prefab.transform, true);
            var particles = bubbles.GetComponent<ParticleSystem>().main;
            particles.startColor = new ParticleSystem.MinMaxGradient(
                new Color(.26f, .008f, .018f), new Color(.65f, .05f, .075f));
            heatedEffects.Find("SFX").SetParent(prefab.transform, true);
            Object.DestroyImmediate(smelter.m_addWoodSwitch.gameObject);
            Object.DestroyImmediate(smelter);
            Object.DestroyImmediate(heatedEffects.gameObject);
            Object.DestroyImmediate(prefab.GetComponentInChildren<GuidePoint>(true).gameObject);

            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return;

            MeshRenderer surface = prefab.GetComponentInChildren<WaterVolume>(true).m_waterSurface;
            GameObject shell = prefab.GetComponent<WearNTear>().m_new;
            Shader shader = shell.GetComponentInChildren<MeshRenderer>(true).sharedMaterial.shader;
            BloodBathLiquid.Configure(surface, shader);
        }
    }
}
