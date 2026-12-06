using Jotunn.Managers;
using UnityEngine;
using UnityEngine.Rendering;

namespace Vampirizm.Building
{
    internal static class BloodAltarEffects
    {
        internal static void Build(GameObject prefab)
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return;

            var root = new GameObject("blood_altar_ambience") { layer = prefab.layer };
            root.transform.SetParent(prefab.transform, false);
            root.SetActive(false);
            CreateDarkWisps(root.transform);
            CreateRedHaze(root.transform);
            CreateBloodDrops(root.transform);
            CreateRedGlints(root.transform);

            var glow = new GameObject("Crimson glow") { layer = prefab.layer };
            glow.transform.SetParent(root.transform, false);
            glow.transform.localPosition = new Vector3(0f, 1.05f, 0f);
            Light light = glow.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1f, .035f, .06f);
            light.intensity = 1f;
            light.range = 2.4f;
            light.shadows = LightShadows.None;
            root.SetActive(true);
        }

        private static void CreateDarkWisps(Transform parent)
        {
            Material material = CopyMaterial("vfx_ghost_spawn", "wraith_smoke", "Blood altar dark wisps");
            if (material == null) return;
            ParticleSystem particles = CreateSystem(parent, "Dark base wisps", material, new Vector3(0f, .06f, 0f), 112);
            var main = particles.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.3f, 2.4f);
            main.startSize = new ParticleSystem.MinMaxCurve(.2f, .4f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(.025f, .012f, .03f, .55f), new Color(.09f, .025f, .045f, .7f));
            var emission = particles.emission;
            emission.rateOverTime = 36f;
            var shape = particles.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = .62f;
            shape.radiusThickness = .45f;
            shape.rotation = new Vector3(90f, 0f, 0f);
            shape.scale = new Vector3(1f, 1.25f, 1f);
            SetDrift(particles, .025f, .05f, .12f);
            SetFadeAndGrowth(particles, 1.5f);
            SetNoise(particles, .07f);
        }

        private static void CreateRedHaze(Transform parent)
        {
            Material material = CopyMaterial("vfx_odin_despawn", "grave_fog", "Blood altar red haze");
            if (material == null) return;
            if (material.HasProperty("_EmisColor")) material.SetColor("_EmisColor", new Color(.16f, .006f, .012f, 0f));
            ParticleSystem particles = CreateSystem(parent, "Soft crimson haze", material, new Vector3(0f, .91f, 0f), 64);
            var main = particles.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.4f, 2.4f);
            main.startSize = new ParticleSystem.MinMaxCurve(.18f, .34f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(.65f, .012f, .035f, .25f), new Color(1f, .045f, .075f, .4f));
            var emission = particles.emission;
            emission.rateOverTime = 20f;
            SetBox(particles, new Vector3(.8f, .05f, 1.05f));
            SetDrift(particles, .035f, .06f, .16f);
            SetFadeAndGrowth(particles, 1.6f);
            SetNoise(particles, .045f);
        }

        private static void CreateBloodDrops(Transform parent)
        {
            Material material = CopyMaterial("fx_bloodweapon_hit", "water_drop_noemissive", "Blood altar droplets");
            if (material == null) return;
            if (material.HasProperty("_EmisColor")) material.SetColor("_EmisColor", new Color(.08f, .002f, .005f, 0f));
            ParticleSystem particles = CreateSystem(parent, "Floating blood drops", material, new Vector3(0f, .89f, 0f), 40);
            var main = particles.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.5f, 2.6f);
            main.startSize3D = true;
            main.startSizeX = new ParticleSystem.MinMaxCurve(.018f, .032f);
            main.startSizeY = new ParticleSystem.MinMaxCurve(.03f, .055f);
            main.startSizeZ = .025f;
            main.startRotation = 0f;
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(.45f, .008f, .018f), new Color(.9f, .025f, .045f));
            var emission = particles.emission;
            emission.rateOverTime = 10f;
            SetBox(particles, new Vector3(.7f, .04f, .95f));
            SetDrift(particles, .055f, .13f, .28f);
            SetFadeAndGrowth(particles, .35f);
            SetNoise(particles, .025f);
        }

        private static void CreateRedGlints(Transform parent)
        {
            Material material = CreateGlintMaterial("Blood altar red glints");
            if (material == null) return;
            ParticleSystem particles = CreateSystem(parent, "Red glints", material, new Vector3(0f, 1.02f, 0f), 24);
            var main = particles.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(.9f, 1.8f);
            main.startSize = new ParticleSystem.MinMaxCurve(.04f, .09f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1f, .015f, .035f, .65f), new Color(1f, .07f, .11f, .9f));
            var emission = particles.emission;
            emission.rateOverTime = 8f;
            SetBox(particles, new Vector3(.95f, .3f, 1.25f));
            SetDrift(particles, .025f, .02f, .08f);
            SetFadeAndGrowth(particles, .05f);
            var size = particles.sizeOverLifetime;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, .05f), new Keyframe(.2f, 1f), new Keyframe(.45f, .3f),
                new Keyframe(.65f, .8f), new Keyframe(1f, .05f)));
            SetNoise(particles, .025f);
        }

        internal static ParticleSystem CreateSystem(Transform parent, string name, Material material, Vector3 position, int limit)
        {
            var go = new GameObject(name) { layer = parent.gameObject.layer };
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            ParticleSystem particles = go.AddComponent<ParticleSystem>();
            particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = particles.main;
            main.duration = 4f;
            main.loop = true;
            main.prewarm = true;
            main.playOnAwake = true;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.cullingMode = ParticleSystemCullingMode.Pause;
            main.startSpeed = 0f;
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.gravityModifier = 0f;
            main.maxParticles = limit;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.sortMode = ParticleSystemSortMode.Distance;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return particles;
        }

        private static void SetBox(ParticleSystem particles, Vector3 scale)
        {
            var shape = particles.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = scale;
        }

        private static void SetDrift(ParticleSystem particles, float sideways, float minRise, float maxRise)
        {
            var velocity = particles.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.Local;
            velocity.x = new ParticleSystem.MinMaxCurve(-sideways, sideways);
            velocity.y = new ParticleSystem.MinMaxCurve(minRise, maxRise);
            velocity.z = new ParticleSystem.MinMaxCurve(-sideways, sideways);
        }

        internal static void SetFadeAndGrowth(ParticleSystem particles, float endSize)
        {
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[]
                {
                    new GradientAlphaKey(0f, 0f), new GradientAlphaKey(.85f, .2f),
                    new GradientAlphaKey(.65f, .6f), new GradientAlphaKey(0f, 1f)
                });
            var color = particles.colorOverLifetime;
            color.enabled = true;
            color.color = new ParticleSystem.MinMaxGradient(gradient);
            var size = particles.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, .65f, 1f, endSize));
        }

        private static void SetNoise(ParticleSystem particles, float strength)
        {
            var noise = particles.noise;
            noise.enabled = true;
            noise.strength = strength;
            noise.frequency = .6f;
            noise.scrollSpeed = .15f;
            noise.quality = ParticleSystemNoiseQuality.Low;
        }

        internal static Material CreateGlintMaterial(string name) =>
            CopyMaterial("Pickable_Thistle", "light_glow", name);

        private static Material CopyMaterial(string prefabName, string materialName, string name)
        {
            GameObject source = PrefabManager.Instance.GetPrefab(prefabName);
            if (source != null)
                foreach (ParticleSystemRenderer renderer in source.GetComponentsInChildren<ParticleSystemRenderer>(true))
                foreach (Material material in renderer.sharedMaterials)
                {
                    if (material == null || material.name != materialName || material.shader == null || !material.shader.isSupported) continue;
                    var copy = new Material(material) { name = name };
                    if (copy.HasProperty("_Color")) copy.SetColor("_Color", Color.white);
                    if (copy.HasProperty("_TintColor")) copy.SetColor("_TintColor", Color.white);
                    if (copy.HasProperty("_InvFade")) copy.SetFloat("_InvFade", 6f);
                    if (copy.HasProperty("_ZFadeDistance")) copy.SetFloat("_ZFadeDistance", .15f);
                    return copy;
                }
            Plugin.Warn($"Could not find {prefabName}/{materialName} for {name}; skipping that particle layer.");
            return null;
        }
    }
}
