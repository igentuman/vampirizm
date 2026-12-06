using System.Collections.Generic;
using Jotunn.Managers;
using UnityEngine;
using UnityEngine.Rendering;
using Vampirizm.Items;

namespace Vampirizm.Building
{
    internal sealed class HeartOfDarknessVisual : MonoBehaviour
    {
        private const float LightIntensity = 2.2f;
        [SerializeField] private Transform _crystal;
        [SerializeField] private Light _light;

        internal static void Build(GameObject prefab)
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return;

            var floor = PrefabManager.Instance.GetPrefab("stone_floor_2x2").GetComponent<WearNTear>();
            Material stoneSource = floor.m_new.GetComponentInChildren<MeshRenderer>(true).sharedMaterial;
            var stone = CreateSlate(stoneSource, "Dark slate", new Color(.39f, .35f, .39f));
            var bevel = CreateSlate(stoneSource, "Slate bevel", new Color(.57f, .51f, .55f));
            Texture2D blood = ItemVisuals.LoadTexture("tex_orb_of_vampire");
            var inlay = CreateRuby(stoneSource.shader, blood, "Crimson inlay", .8f);
            AddFacetedMesh(prefab.transform, "Slate pedestal", 12,
                new[]
                {
                    new Vector4(0f, .015f, 0f, 0f),
                    new Vector4(.53f, .015f, 0f, 0f),
                    new Vector4(.6f, .085f, 0f, .055f),
                    new Vector4(.55f, .207f, 0f, 0f),
                    new Vector4(.47f, .245f, 0f, 0f),
                    new Vector4(.428f, .248f, 0f, 0f),
                    new Vector4(0f, .255f, 0f, 0f)
                },
                new[] { stone, bevel, inlay }, new[] { 0, 1, 0, 1, 2, 0 }, planarCaps: true);

            var dark = CreateRuby(stoneSource.shader, blood, "Deep garnet", .45f);
            var red = CreateRuby(stoneSource.shader, blood, "Blood ruby", 1.65f);
            var core = CreateRuby(stoneSource.shader, blood, "Luminous facets", 3.2f);
            Transform crystal = AddFacetedMesh(prefab.transform, "Blood crystal", 7,
                new[]
                {
                    new Vector4(0f, -.55f, -.12f, 0f),
                    new Vector4(.22f, -.23f, -.085f, .19f),
                    new Vector4(.34f, -.01f, -.035f, 0f),
                    new Vector4(.265f, .31f, .085f, .22f),
                    new Vector4(0f, .77f, .24f, 0f)
                },
                new[] { dark, red, core }, new[] { -1, -1, -1, -1 }, planarCaps: false);
            crystal.localPosition = Vector3.up * .94f;

            var light = CreateChild(crystal, "Crimson light").AddComponent<Light>();
            light.transform.localPosition = Vector3.up * .16f;
            light.type = LightType.Point;
            light.color = new Color(1f, .11f, .16f);
            light.intensity = LightIntensity;
            light.range = 4.1f;
            light.renderMode = LightRenderMode.ForcePixel;
            light.shadows = LightShadows.None;
            AddGlowEffects(crystal, prefab.transform);

            var visual = prefab.AddComponent<HeartOfDarknessVisual>();
            visual._crystal = crystal;
            visual._light = light;
        }

        private void Update()
        {
            _crystal.Rotate(Vector3.up, 16f * Time.deltaTime, Space.Self);
            float pulse = Mathf.Sin(Time.time * 1.6f);
            _crystal.localPosition = Vector3.up * (.94f + .055f * pulse);
            // Valheim destroys Light components on the hammer's placement preview.
            if (_light != null) _light.intensity = LightIntensity + .35f * pulse;
        }

        private static Material CreateSlate(Material source, string name, Color color)
        {
            var material = new Material(source) { name = name, color = color };
            if (material.HasProperty("_RippleDistance")) material.SetFloat("_RippleDistance", 0f);
            if (material.HasProperty("_MossTex")) material.SetTexture("_MossTex", null);
            if (material.HasProperty("_MossColor")) material.SetColor("_MossColor", color);
            return material;
        }

        private static Material CreateRuby(Shader shader, Texture2D texture, string name, float intensity)
        {
            var material = new Material(shader) { name = name, mainTexture = texture, color = Color.white };
            if (material.HasProperty("_Glossiness")) material.SetFloat("_Glossiness", .55f);
            if (material.HasProperty("_EmissionColor"))
            {
                if (material.HasProperty("_EmissionMap")) material.SetTexture("_EmissionMap", texture);
                material.SetColor("_EmissionColor", new Color(intensity, intensity * .58f, intensity * .7f));
                material.EnableKeyword("_EMISSION");
            }
            return material;
        }

        // Ring profile: radius, height, horizontal offset and twist in radians.
        // Each triangle has its own normals so the crystal catches light in distinct facets.
        private static Transform AddFacetedMesh(Transform parent, string name, int sides,
            Vector4[] profile, Material[] materials, int[] bandMaterials, bool planarCaps)
        {
            var vertices = new List<Vector3>();
            var uv = new List<Vector2>();
            var triangles = new List<int>[materials.Length];
            for (int material = 0; material < materials.Length; material++)
                triangles[material] = new List<int>();

            float horizontalRepeats = planarCaps ? 3f : 1f;
            for (int band = 0; band < profile.Length - 1; band++)
            for (int side = 0; side < sides; side++)
            {
                Vector4 lower = profile[band];
                Vector4 upper = profile[band + 1];
                int next = (side + 1) % sides;
                Vector3 a = RingVertex(lower, side, sides);
                Vector3 b = RingVertex(lower, next, sides);
                Vector3 c = RingVertex(upper, side, sides);
                Vector3 d = RingVertex(upper, next, sides);
                bool planar = planarCaps && upper.y - lower.y < .015f;
                float u = horizontalRepeats * side / sides;
                float uNext = horizontalRepeats * (side + 1) / sides;
                Vector2 uvA = TextureCoordinates(a, u, planar);
                Vector2 uvB = TextureCoordinates(b, uNext, planar);
                Vector2 uvC = TextureCoordinates(c, u, planar);
                Vector2 uvD = TextureCoordinates(d, uNext, planar);
                int material = bandMaterials[band];
                if (lower.x > 0f)
                    AddTriangle(triangles[material >= 0 ? material : (side + band) % materials.Length],
                        a, c, b, uvA, uvC, uvB);
                if (upper.x > 0f)
                    AddTriangle(triangles[material >= 0 ? material : (side + band + 1) % materials.Length],
                        b, c, d, uvB, uvC, uvD);
            }

            var mesh = new Mesh { name = name, subMeshCount = materials.Length };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uv);
            for (int material = 0; material < materials.Length; material++)
                mesh.SetTriangles(triangles[material], material);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();

            GameObject model = CreateChild(parent, name);
            model.AddComponent<MeshFilter>().sharedMesh = mesh;
            model.AddComponent<MeshRenderer>().sharedMaterials = materials;
            return model.transform;

            void AddTriangle(List<int> indices, Vector3 a, Vector3 b, Vector3 c, Vector2 uvA, Vector2 uvB, Vector2 uvC)
            {
                indices.Add(vertices.Count);
                indices.Add(vertices.Count + 1);
                indices.Add(vertices.Count + 2);
                vertices.Add(a);
                vertices.Add(b);
                vertices.Add(c);
                uv.Add(uvA);
                uv.Add(uvB);
                uv.Add(uvC);
            }
        }

        private static Vector2 TextureCoordinates(Vector3 point, float u, bool planar) =>
            planar ? new Vector2(point.x, point.z) : new Vector2(u, point.y);

        private static Vector3 RingVertex(Vector4 ring, int side, int sides)
        {
            float angle = 2f * Mathf.PI * side / sides + ring.w;
            float radius = ring.x * (side % 2 == 0 ? 1f : .89f);
            return new Vector3(ring.z + radius * Mathf.Cos(angle), ring.y, radius * Mathf.Sin(angle));
        }

        private static void AddGlowEffects(Transform crystal, Transform parent)
        {
            Material material = BloodAltarEffects.CreateGlintMaterial("Heart of Darkness glow");
            if (material == null) return;

            var haloMaterial = new Material(material) { name = "Heart of Darkness halo", mainTexture = CreateHaloTexture() };
            haloMaterial.mainTextureScale = Vector2.one;
            haloMaterial.mainTextureOffset = Vector2.zero;
            ParticleSystem halo = BloodAltarEffects.CreateSystem(crystal, "Crimson halo", haloMaterial, Vector3.up * .08f, 1);
            var haloMain = halo.main;
            haloMain.startLifetime = haloMain.duration;
            haloMain.startSize = 2f;
            haloMain.startColor = new Color(1f, .025f, .07f, .36f);
            var haloShape = halo.shape;
            haloShape.enabled = false;
            var haloEmission = halo.emission;
            haloEmission.rateOverTime = 0f;
            haloEmission.SetBursts(new[] { new ParticleSystem.Burst(0f, 1) });

            ParticleSystem particles = BloodAltarEffects.CreateSystem(parent, "Crimson embers", material,
                Vector3.up * .8f, 36);
            var main = particles.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.5f, 2.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(.06f, .14f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1f, .075f, .14f, .82f), new Color(1f, .32f, .25f, 1f));
            main.gravityModifier = -.025f;
            var emission = particles.emission;
            emission.rateOverTime = 12f;
            var shape = particles.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = .48f;
            var color = particles.colorOverLifetime;
            color.enabled = true;
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, .28f), new GradientAlphaKey(0f, 1f) });
            color.color = fade;
        }

        private static Texture2D CreateHaloTexture()
        {
            const int size = 64;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false, true)
            {
                name = "Heart of Darkness halo falloff",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                var uv = new Vector2(2f * x / (size - 1) - 1f, 2f * y / (size - 1) - 1f);
                float falloff = Mathf.Clamp01(1f - uv.sqrMagnitude);
                pixels[y * size + x] = new Color(falloff, falloff, falloff, falloff * falloff);
            }
            texture.SetPixels(pixels);
            texture.Apply(false, true);
            return texture;
        }

        private static GameObject CreateChild(Transform parent, string name)
        {
            var child = new GameObject(name) { layer = parent.gameObject.layer };
            child.transform.SetParent(parent, false);
            return child;
        }
    }
}
