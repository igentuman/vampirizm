using System;
using System.Collections.Generic;
using Jotunn.Configs;
using Jotunn.Entities;
using Jotunn.Managers;
using UnityEngine;
using Vampirizm.Items;

namespace Vampirizm.Building
{
    internal sealed class HeartOfDarkness : MonoBehaviour
    {
        internal const string PrefabName = "vampirizm_heart_of_darkness";
        private const float RestRadius = 6f;
        private static readonly HashSet<HeartOfDarkness> PlacedHearts = new HashSet<HeartOfDarkness>();
        private ZNetView _view;

        internal bool IsPlaced => isActiveAndEnabled && _view != null && _view.IsValid();

        internal static void Register() => PrefabManager.OnVanillaPrefabsAvailable += AddPiece;

        private static void AddPiece()
        {
            PrefabManager.OnVanillaPrefabsAvailable -= AddPiece;
            try
            {
                var prefab = PrefabManager.Instance.CreateEmptyPrefab(PrefabName);
                prefab.layer = LayerMask.NameToLayer("piece");
                prefab.GetComponent<ZNetView>().m_type = ZDO.ObjectType.Solid;
                DestroyImmediate(prefab.GetComponent<MeshRenderer>());
                DestroyImmediate(prefab.GetComponent<MeshFilter>());
                var collider = prefab.GetComponent<BoxCollider>();
                collider.center = new Vector3(0f, .13f, 0f);
                collider.size = new Vector3(1.05f, .26f, 1.05f);

                var piece = prefab.AddComponent<Piece>();
                piece.m_comfort = 1;
                piece.m_comfortGroup = Piece.ComfortGroup.Fire;
                piece.m_noInWater = true;
                piece.m_noClipping = true;
                piece.m_usage = Piece.UsageTagFlags.Furniture | Piece.UsageTagFlags.Lighting;
                var wear = prefab.AddComponent<WearNTear>();
                wear.m_materialType = WearNTear.MaterialType.Stone;
                wear.m_noRoofWear = false;
                // This furniture can sit on floors that cannot support structural stone.
                wear.m_noSupportWear = false;
                wear.m_burnable = false;
                wear.m_supports = false;
                StonePieceSounds.Apply(piece, wear);

                prefab.AddComponent<HeartOfDarkness>();
                HeartOfDarknessVisual.Build(prefab);
                PieceManager.Instance.AddPiece(new CustomPiece(prefab, false, new PieceConfig
                {
                    Name = "$piece_vampirizm_heart_of_darkness",
                    Description = "$piece_vampirizm_heart_of_darkness_description",
                    PieceTable = "Hammer",
                    Category = "Furniture",
                    Icon = ItemVisuals.LoadIcon("heart_of_darkness"),
                    Requirements = new[]
                    {
                        new RequirementConfig("Stone", 5, 0, true),
                        new RequirementConfig("Ruby", 1, 0, true),
                        new RequirementConfig("SurtlingCore", 1, 0, true)
                    }
                }));
            }
            catch (Exception exception)
            {
                Plugin.Warn($"Could not register Heart of Darkness: {exception}");
            }
        }

        private void Awake() => _view = GetComponent<ZNetView>();

        private void OnEnable()
        {
            if (IsPlaced) PlacedHearts.Add(this);
        }

        private void OnDisable() => PlacedHearts.Remove(this);

        internal static bool IsNear(Vector3 point)
        {
            foreach (var heart in PlacedHearts)
                if (heart.IsPlaced && (heart.transform.position - point).sqrMagnitude <= RestRadius * RestRadius)
                    return true;
            return false;
        }
    }
}
