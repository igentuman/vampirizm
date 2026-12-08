using System.Collections.Generic;
using Jotunn.Managers;
using UnityEngine;

namespace Vampirizm.Building
{
    internal static class BloodBathBasin
    {
        // Radius and height from the underside, up over the rim and down to the interior floor.
        // The interior ledge meets the hot tub's existing seats.
        private static readonly Vector2[] Profile =
        {
            new Vector2(0f, .022f), new Vector2(1.40f, .022f), new Vector2(1.54f, .08f),
            new Vector2(1.56f, .18f), new Vector2(1.49f, .24f), new Vector2(1.51f, .67f),
            new Vector2(1.61f, .73f), new Vector2(1.63f, .88f), new Vector2(1.57f, .96f),
            new Vector2(1.43f, .96f), new Vector2(1.37f, .89f), new Vector2(1.36f, .53f),
            new Vector2(1.32f, .46f), new Vector2(1.11f, .46f), new Vector2(1.07f, .42f),
            new Vector2(1.07f, .18f), new Vector2(0f, .18f)
        };

        internal static void Build(GameObject prefab, Piece piece)
        {
            var wear = prefab.GetComponent<WearNTear>();
            GameObject block = PrefabManager.Instance.GetPrefab("blackmarble_2x2x1");
            var marble = block.GetComponent<WearNTear>();
            Material intact = marble.m_new.GetComponentInChildren<MeshRenderer>(true).sharedMaterial;
            Material worn = marble.m_worn.GetComponentInChildren<MeshRenderer>(true).sharedMaterial;

            Mesh high = CreateMesh(48);
            Mesh low = CreateMesh(24);
            ReplaceShell(wear.m_new, high, low, intact);
            ReplaceShell(wear.m_worn, high, low, worn);
            ReplaceShell(wear.m_broken, high, low, worn);
            prefab.GetComponent<LODGroup>().RecalculateBounds();

            var wall = prefab.GetComponentInChildren<MeshCollider>(true);
            wall.sharedMesh = low;
            wall.transform.localPosition = wear.m_new.transform.Find("high").localPosition;
            wall.transform.localScale = Vector3.one;
            // The upper boxes follow the old heater. Keep the low boxes used for placement.
            foreach (var box in wall.transform.parent.GetComponentsInChildren<BoxCollider>(true))
            {
                if (box.transform.localPosition.y > .2f)
                    Object.DestroyImmediate(box.gameObject);
                else
                    box.size = new Vector3(2.12f, box.size.y, 2.36f);
            }

            wear.m_materialType = WearNTear.MaterialType.Marble;
            wear.m_burnable = false;
            wear.m_autoCreateFragments = false;
            wear.m_fragmentRoots = null;
            Object.DestroyImmediate(prefab.transform.Find("Destruction").gameObject);
            piece.m_placeEffect = block.GetComponent<Piece>().m_placeEffect;
            wear.m_hitEffect = marble.m_hitEffect;
            wear.m_destroyedEffect = marble.m_destroyedEffect;
        }

        private static void ReplaceShell(GameObject model, Mesh high, Mesh low, Material material)
        {
            foreach (var filter in model.GetComponentsInChildren<MeshFilter>(true))
            {
                filter.sharedMesh = filter.name == "high" ? high : low;
                filter.GetComponent<MeshRenderer>().sharedMaterial = material;
            }
        }

        private static Mesh CreateMesh(int sides)
        {
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            for (int ring = 1; ring < Profile.Length; ring++)
            {
                Vector2 lower = Profile[ring - 1];
                Vector2 upper = Profile[ring];
                int start = vertices.Count;
                for (int i = 0; i < sides; i++)
                {
                    float angle = 2f * Mathf.PI * i / sides;
                    var direction = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                    vertices.Add(direction * lower.x + Vector3.up * lower.y);
                    vertices.Add(direction * upper.x + Vector3.up * upper.y);

                    int a = start + i * 2;
                    int b = start + (i + 1) % sides * 2;
                    if (lower.x > 0f)
                    {
                        triangles.Add(a);
                        triangles.Add(a + 1);
                        triangles.Add(b);
                    }
                    if (upper.x > 0f)
                    {
                        triangles.Add(b);
                        triangles.Add(a + 1);
                        triangles.Add(b + 1);
                    }
                }
            }

            var mesh = new Mesh { name = $"Blood Bath basin ({sides} sides)" };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            return mesh;
        }
    }
}
