using System;
using System.IO;
using Jotunn.Managers;
using Jotunn.Utils;
using Newtonsoft.Json;
using UnityEngine;
using UnityEngine.Rendering;
using Vampirizm.Items;

namespace Vampirizm.Building
{
    internal static class TrophyStandModel
    {
        internal const int InlaySlot = 3;
        internal const float IdleGlow = .32f;
        internal static readonly Color GlowColor = new Color32(33, 117, 125, 255);
        private const string ResourcePrefix = "Vampirizm.Assets.";

        private sealed class ModelData
        {
            public float[] vertices { get; set; }
            public float[] normals { get; set; }
            public float[] uv { get; set; }
            public int[][] submeshes { get; set; }
            public CollisionData collider { get; set; }
        }

        private sealed class CollisionData
        {
            public float[] vertices { get; set; }
            public int[] triangles { get; set; }
        }

        internal static void Build(GameObject prefab, TrophyStandVisual visual)
        {
            ModelData data;
            using (var stream = typeof(TrophyStandModel).Assembly.GetManifestResourceStream(ResourcePrefix + "trophy_stand.mesh.json"))
            using (var reader = new StreamReader(stream ?? throw new InvalidOperationException("Missing Trophy Stand mesh.")))
                data = JsonConvert.DeserializeObject<ModelData>(reader.ReadToEnd());

            var collision = new Mesh { name = "Trophy Stand collider", vertices = ToVectors(data.collider.vertices) };
            collision.SetTriangles(data.collider.triangles, 0);
            var collider = prefab.AddComponent<MeshCollider>();
            collider.sharedMesh = collision;
            collider.convex = true;

            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return;

            var uv = new Vector2[data.uv.Length / 2];
            for (int i = 0; i < uv.Length; i++)
                uv[i] = new Vector2(data.uv[2 * i], data.uv[2 * i + 1]);

            var mesh = new Mesh
            {
                name = "Trophy Stand",
                vertices = ToVectors(data.vertices),
                normals = ToVectors(data.normals),
                uv = uv,
                subMeshCount = data.submeshes.Length
            };
            for (int i = 0; i < data.submeshes.Length; i++)
                mesh.SetTriangles(data.submeshes[i], i, false);
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();

            Transform pedestal = TrophyStand.AddChild(prefab.transform, "Slate pedestal", Vector3.zero);
            pedestal.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = pedestal.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = CreateMaterials();

            var light = TrophyStand.AddChild(prefab.transform, "Trophy glow", Vector3.up * .32f).gameObject.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = GlowColor;
            light.range = 1.15f;
            light.intensity = 0.9f;
            light.shadows = LightShadows.None;
            light.enabled = false;
            visual.SetPresentation(renderer, light, CreateGlowParticles(prefab.transform));
        }

        private static ParticleSystem CreateGlowParticles(Transform parent)
        {
            Material material = BloodAltarEffects.CreateGlintMaterial("Trophy stand teal glow");
            if (material == null) return null;

            ParticleSystem glow = BloodAltarEffects.CreateSystem(parent, "Teal motes", material, Vector3.up * .30f, 20);
            var main = glow.main;
            main.playOnAwake = false;
            main.prewarm = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.5f, 2.6f);
            main.startSize = new ParticleSystem.MinMaxCurve(.07f, .14f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(.06f, .12f);
            main.startColor = new Color(GlowColor.r, GlowColor.g, GlowColor.b, .75f);

            var shape = glow.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.rotation = new Vector3(-90f, 0f, 0f);
            shape.angle = 8f;
            shape.radius = .32f;
            shape.radiusThickness = .35f;

            var emission = glow.emission;
            emission.rateOverTime = 6f;
            BloodAltarEffects.SetFadeAndGrowth(glow, 1.25f);
            return glow;
        }

        private static Material[] CreateMaterials()
        {
            Shader shader = Shader.Find("Standard");
            if (shader == null || !shader.isSupported)
            {
                var stone = PrefabManager.Instance.GetPrefab("stone_floor_2x2")?.GetComponent<WearNTear>();
                var source = stone?.m_new != null ? stone.m_new.GetComponentInChildren<MeshRenderer>(true) : null;
                if (source != null) shader = source.sharedMaterial.shader;
            }
            Texture2D diffuse = ItemVisuals.LoadTexture("trophy_stand_diffuse");
            Texture2D normal = LoadNormal();
            return new[]
            {
                CreateMaterial(shader, diffuse, normal, "Slate", .13f, 0f),
                CreateMaterial(shader, diffuse, normal, "Recessed slate", .09f, 0f),
                CreateMaterial(shader, diffuse, normal, "Weathered metal", .38f, .68f),
                CreateMaterial(shader, diffuse, normal, "Ectoplasm", .54f, .06f, emissive: true)
            };
        }

        private static Material CreateMaterial(Shader shader, Texture2D diffuse, Texture2D normal,
            string name, float smoothness, float metallic, bool emissive = false)
        {
            var material = new Material(shader) { name = name, mainTexture = diffuse, color = Color.white };
            if (material.HasProperty("_Glossiness")) material.SetFloat("_Glossiness", smoothness);
            if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", metallic);
            if (material.HasProperty("_RippleDistance")) material.SetFloat("_RippleDistance", 0f);
            if (material.HasProperty("_MossTex")) material.SetTexture("_MossTex", null);
            if (normal != null && material.HasProperty("_BumpMap"))
            {
                material.SetTexture("_BumpMap", normal);
                if (material.HasProperty("_BumpScale")) material.SetFloat("_BumpScale", .7f);
                material.EnableKeyword("_NORMALMAP");
            }
            if (emissive && material.HasProperty("_EmissionColor"))
            {
                material.SetColor("_EmissionColor", GlowColor * IdleGlow);
                material.EnableKeyword("_EMISSION");
            }
            return material;
        }

        private static Texture2D LoadNormal()
        {
            using (var stream = typeof(TrophyStandModel).Assembly.GetManifestResourceStream(ResourcePrefix + "trophy_stand_normal.png"))
            using (var buffer = new MemoryStream())
            {
                if (stream == null) return null;
                stream.CopyTo(buffer);
                var texture = new Texture2D(2, 2, TextureFormat.RGBA32, true, true) { name = "Trophy Stand normal" };
                if (!AssetUtils.LoadImage(texture, buffer.ToArray()))
                {
                    UnityEngine.Object.DestroyImmediate(texture);
                    return null;
                }
                Color32[] pixels = texture.GetPixels32();
                // Pack the linear normal into Unity's red/alpha and green channels.
                for (int i = 0; i < pixels.Length; i++)
                    pixels[i] = new Color32(255, pixels[i].g, 255, pixels[i].r);
                texture.SetPixels32(pixels);
                texture.Apply(true, true);
                texture.anisoLevel = 4;
                return texture;
            }
        }

        private static Vector3[] ToVectors(float[] values)
        {
            var result = new Vector3[values.Length / 3];
            for (int i = 0; i < result.Length; i++)
                result[i] = new Vector3(values[3 * i], values[3 * i + 1], values[3 * i + 2]);
            return result;
        }
    }
}
