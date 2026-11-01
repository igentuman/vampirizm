using System;
using System.Collections.Generic;
using System.IO;
using Jotunn.Managers;
using Jotunn.Utils;
using Newtonsoft.Json;
using UnityEngine;
using Vampirizm.Items;

namespace Vampirizm.Building
{
    internal static class BloodAltarModel
    {
        [JsonObject(MemberSerialization.OptIn)]
        private sealed class ModelData
        {
            [JsonProperty] public float[] vertices { get; set; }
            [JsonProperty] public float[] normals { get; set; }
            [JsonProperty] public float[] uv { get; set; }
            [JsonProperty] public int[] triangles { get; set; }
        }

        internal static void Build(GameObject prefab)
        {
            ModelData model;
            using (Stream stream = typeof(BloodAltarModel).Assembly.GetManifestResourceStream("Vampirizm.Assets.blood_altar.mesh.json"))
            {
                if (stream == null) throw new InvalidOperationException("Missing blood altar mesh.");
                using (var reader = new StreamReader(stream)) model = JsonConvert.DeserializeObject<ModelData>(reader.ReadToEnd());
            }

            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var uv = new List<Vector2>();
            for (int i = 0; i < model.vertices.Length / 3; i++)
            {
                vertices.Add(new Vector3(model.vertices[i * 3], model.vertices[i * 3 + 1], model.vertices[i * 3 + 2]));
                normals.Add(new Vector3(model.normals[i * 3], model.normals[i * 3 + 1], model.normals[i * 3 + 2]));
                uv.Add(new Vector2(model.uv[i * 2], model.uv[i * 2 + 1]));
            }
            var mesh = new Mesh { name = "blood_altar" };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(model.triangles, 0);
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();

            Material material = CreateMaterial();
            foreach (LODGroup lod in prefab.GetComponentsInChildren<LODGroup>(true))
                UnityEngine.Object.DestroyImmediate(lod);
            foreach (Renderer renderer in prefab.GetComponentsInChildren<Renderer>(true))
                UnityEngine.Object.DestroyImmediate(renderer);
            foreach (MeshFilter filter in prefab.GetComponentsInChildren<MeshFilter>(true))
                UnityEngine.Object.DestroyImmediate(filter);
            foreach (Collider collider in prefab.GetComponentsInChildren<Collider>(true))
                if (!collider.isTrigger) UnityEngine.Object.DestroyImmediate(collider);
            foreach (Transform child in prefab.GetComponentsInChildren<Transform>(true))
                if (child.CompareTag("snappoint")) UnityEngine.Object.DestroyImmediate(child.gameObject);

            var visual = new GameObject("blood_altar_model") { layer = prefab.layer };
            visual.transform.SetParent(prefab.transform, false);
            visual.AddComponent<MeshFilter>().sharedMesh = mesh;
            visual.AddComponent<MeshRenderer>().sharedMaterial = material;
            visual.AddComponent<MeshCollider>().sharedMesh = mesh;
            BoxCollider sole = visual.AddComponent<BoxCollider>();
            sole.center = new Vector3(0f, .0125f, 0f);
            sole.size = new Vector3(1f, .025f, 1f);

            WearNTear wear = prefab.GetComponent<WearNTear>();
            wear.m_new = wear.m_worn = wear.m_broken = wear.m_wet = null;
            wear.m_snow = wear.m_snowWorn = wear.m_snowBroken = null;
            wear.m_nonSolidRenderers?.Clear();
            wear.m_fragmentRoots = new[] { visual };
        }

        private static Material CreateMaterial()
        {
            GameObject stone = PrefabManager.Instance.GetPrefab("stone_floor_2x2");
            WearNTear wear = stone != null ? stone.GetComponent<WearNTear>() : null;
            Renderer renderer = wear?.m_new != null ? wear.m_new.GetComponentInChildren<Renderer>(true) : null;
            if (renderer == null && stone != null) renderer = stone.GetComponentInChildren<MeshRenderer>(true);
            var material = renderer != null ? new Material(renderer.sharedMaterial) : new Material(Shader.Find("Standard"));
            material.name = "vampirizm_blood_altar";
            if (material.HasProperty("_RippleDistance")) material.SetFloat("_RippleDistance", 0f);
            foreach (string property in new[] { "_BumpMap", "_MetallicGlossMap", "_EmissionMap", "_MossTex" })
                if (material.HasProperty(property)) material.SetTexture(property, null);
            material.DisableKeyword("_EMISSION");
            material.mainTexture = ItemVisuals.LoadTexture("blood_altar.diffuse");
            material.mainTextureScale = Vector2.one;
            material.mainTextureOffset = Vector2.zero;
            if (material.HasProperty("_Color")) material.color = Color.white;
            if (material.HasProperty("_EmissionColor")) material.SetColor("_EmissionColor", Color.black);
            if (material.HasProperty("_Glossiness")) material.SetFloat("_Glossiness", .12f);
            if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", 0f);

            using (Stream stream = typeof(BloodAltarModel).Assembly.GetManifestResourceStream("Vampirizm.Assets.blood_altar.normal.png"))
            using (var buffer = new MemoryStream())
            {
                if (stream == null) throw new InvalidOperationException("Missing blood altar normal map.");
                stream.CopyTo(buffer);
                Texture2D source = AssetUtils.LoadImage(buffer.ToArray());
                var normal = new Texture2D(source.width, source.height, TextureFormat.RGBA32, true, true) { name = "blood_altar_normal" };
                Color32[] pixels = source.GetPixels32();
                UnityEngine.Object.DestroyImmediate(source);
                for (int i = 0; i < pixels.Length; i++)
                    pixels[i] = new Color32(255, pixels[i].g, 255, pixels[i].r);
                normal.SetPixels32(pixels);
                normal.Apply(true, true);
                normal.anisoLevel = 4;
                if (material.HasProperty("_BumpMap"))
                {
                    material.SetTexture("_BumpMap", normal);
                    material.SetTextureScale("_BumpMap", Vector2.one);
                    material.SetTextureOffset("_BumpMap", Vector2.zero);
                    material.EnableKeyword("_NORMALMAP");
                    if (material.HasProperty("_BumpScale")) material.SetFloat("_BumpScale", 1f);
                    Plugin.LogInfo($"Blood altar normal map assigned: {normal.width}x{normal.height}, shader={material.shader.name}, strength=1.");
                }
                else Plugin.Warn($"Blood altar shader {material.shader.name} has no normal map slot.");
            }
            return material;
        }
    }
}
