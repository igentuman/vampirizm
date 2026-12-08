using System;
using Jotunn.Configs;
using Jotunn.Entities;
using Jotunn.Managers;
using UnityEngine;
using Vampirizm.Items;

namespace Vampirizm.Building
{
    internal static class TrophyStand
    {
        private const string PrefabName = "vampirizm_trophy_stand";
        private const string NameKey = "$piece_vampirizm_trophy_stand";

        internal static void Register() => PrefabManager.OnVanillaPrefabsAvailable += AddPiece;

        private static void AddPiece()
        {
            PrefabManager.OnVanillaPrefabsAvailable -= AddPiece;
            try
            {
                GameObject prefab = PrefabManager.Instance.CreateEmptyPrefab(PrefabName);
                prefab.layer = LayerMask.NameToLayer("piece");
                var view = prefab.GetComponent<ZNetView>();
                view.m_persistent = true;
                view.m_type = ZDO.ObjectType.Solid;
                UnityEngine.Object.DestroyImmediate(prefab.GetComponent<MeshRenderer>());
                UnityEngine.Object.DestroyImmediate(prefab.GetComponent<MeshFilter>());
                // Give the Hammer a flat sole for its long-distance ClosestPoint
                // placement probe. The convex body handles the sloped sides.
                var sole = prefab.GetComponent<BoxCollider>();
                sole.center = Vector3.up * .01f;
                sole.size = new Vector3(.54f, .02f, .54f);

                var piece = prefab.AddComponent<Piece>();
                piece.m_usage = Piece.UsageTagFlags.Furniture;
                piece.m_noClipping = true;
                piece.m_noInWater = true;
                piece.m_notOnTiltingSurface = true;

                var wear = prefab.AddComponent<WearNTear>();
                // With stone's minimum of 100, even grounded wood falls short after
                // the distance loss. Use the wood support curve for this small piece.
                wear.m_materialType = WearNTear.MaterialType.Wood;
                wear.m_noSupportWear = true;
                wear.m_supports = false;
                wear.m_comOffset = Vector3.up * .10f;
                wear.m_noRoofWear = false;
                wear.m_burnable = false;
                StonePieceSounds.Apply(piece, wear);

                var stand = prefab.AddComponent<ItemStand>();
                stand.m_name = NameKey;
                stand.m_orientationType = ItemStand.Orientation.None;
                stand.m_supportedTypes.Add(ItemDrop.ItemData.ItemType.Trophy);
                stand.m_canBeRemoved = true;
                stand.m_attachOther = AddChild(prefab.transform, "Trophy mount", Vector3.up * .32f);
                stand.m_dropSpawnPoint = AddChild(prefab.transform, "Trophy drop", new Vector3(0f, .29f, .45f));

                var visual = prefab.AddComponent<TrophyStandVisual>();
                TrophyStandModel.Build(prefab, visual);
                PieceManager.Instance.AddPiece(new CustomPiece(prefab, false, new PieceConfig
                {
                    Name = NameKey,
                    Description = "$piece_vampirizm_trophy_stand_description",
                    PieceTable = "Hammer",
                    Category = "Furniture",
                    Icon = ItemVisuals.LoadIcon("trophy_stand"),
                    Requirements = new[]
                    {
                        new RequirementConfig("Stone", 3, 0, true),
                        new RequirementConfig("Ectoplasm", 1, 0, true)
                    }
                }));
            }
            catch (Exception exception)
            {
                Plugin.Warn($"Could not register Trophy Stand: {exception}");
            }
        }

        internal static Transform AddChild(Transform parent, string name, Vector3 position)
        {
            var child = new GameObject(name) { layer = parent.gameObject.layer };
            child.transform.SetParent(parent, false);
            child.transform.localPosition = position;
            return child.transform;
        }
    }
}
