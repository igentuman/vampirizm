using Jotunn.Managers;
using UnityEngine;

namespace Vampirizm.Abilities
{
    internal static class BloodSplashEffect
    {
        private static readonly string[] SourcePrefabs = { "vfx_BloodHit", "vfx_player_hit" };
        private static Material _material;
        private static bool _materialResolved;

        internal static void Play(Vector3 position, Quaternion direction)
        {
            var root = new GameObject("VampirizmBloodSplash");
            root.transform.SetPositionAndRotation(position, direction);

            CreateDroplets(root.transform);
            CreateMist(root.transform);

            foreach (var particles in root.GetComponentsInChildren<ParticleSystem>())
                particles.Play();
            Object.Destroy(root, 2f);
        }

        internal static void PlayRitual(Vector3 position)
        {
            // Independent preset: bite splashes retain their existing size and particle counts.
            var root = new GameObject("VampirizmRageBloodSplash");
            root.transform.position = position;
            CreateDroplets(root.transform);
            CreateMist(root.transform);
            foreach (var particles in root.GetComponentsInChildren<ParticleSystem>())
            {
                var shape = particles.shape;
                shape.shapeType = ParticleSystemShapeType.Sphere;
                var main = particles.main;
                main.startSpeedMultiplier *= 2.5f;
                main.startSizeMultiplier *= 1.8f;
                main.maxParticles = 48;
                var emission = particles.emission;
                emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 18, 28) });
                particles.Play();
            }
            Object.Destroy(root, 2f);
        }

        private static Transform _cuts;
        private static ParticleSystem _jets, _haze, _fragments;
        private static Mesh _shard;
        private static Material _flesh;

        internal static void PlayRage(Vector3 position, Vector3 cut, bool heavy)
        {
            if (_cuts == null)
            {
                _cuts = new GameObject("Vampirizm claw impacts").transform;
                _jets = CreateDroplets(_cuts);
                _haze = CreateMist(_cuts);
                _fragments = CreateSystem(_cuts, "Torn flesh");
                ConfigureCut(_jets, 24f, 4f, 8.5f, 0.045f, 0.11f, 0.38f, 1.4f, 256);
                var jetColor = _jets.colorOverLifetime;
                jetColor.color = new ParticleSystem.MinMaxGradient(Fade(Color.white, new Color(0.65f, 0.3f, 0.32f), 1f));
                ConfigureCut(_haze, 55f, 0.7f, 2.6f, 0.14f, 0.3f, 0.28f, 0.2f, 80);
                ConfigureCut(_fragments, 36f, 2.4f, 5.8f, 0.07f, 0.17f, 0.76f, 1.25f, 96);
                PrepareFragments(_fragments);
            }
            Vector3 axis = (cut.normalized + Vector3.up * 0.18f).normalized;
            _cuts.SetPositionAndRotation(position, Quaternion.FromToRotation(Vector3.forward, axis));
            // World-space particles keep their trajectory when the next victim moves the emitters.
            var burst = new ParticleSystem.EmitParams { applyShapeToPosition = true };
            _jets.Emit(burst, heavy ? 38 : 18);
            _haze.Emit(burst, heavy ? 11 : 5);
            _fragments.Emit(burst, heavy ? 9 : 3);
        }

        private static void ConfigureCut(ParticleSystem particles, float angle, float slow, float fast,
            float small, float large, float life, float gravity, int capacity)
        {
            var main = particles.main;
            main.startSpeed = new ParticleSystem.MinMaxCurve(slow, fast);
            main.startSize = new ParticleSystem.MinMaxCurve(small, large);
            main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.7f, life);
            main.gravityModifier = gravity;
            main.maxParticles = capacity;
            var shape = particles.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.radius = 0.045f;
            shape.angle = angle;
            var emission = particles.emission;
            emission.enabled = false;
            main.loop = true;
            particles.Play(false);
        }

        private static void PrepareFragments(ParticleSystem particles)
        {
            if (_shard == null)
            {
                _shard = new Mesh { name = "Torn muscle sliver" };
                _shard.vertices = new[] {
                    new Vector3(-0.12f, 0.86f, 0.08f), new Vector3(0.37f, 0.14f, 0.03f),
                    new Vector3(0.03f, -0.67f, -0.08f), new Vector3(-0.31f, -0.19f, 0.09f),
                    new Vector3(0.06f, 0.06f, 0.29f), new Vector3(-0.08f, 0.18f, -0.24f)
                };
                _shard.triangles = new[] { 0,4,1, 1,4,2, 2,4,3, 3,4,0, 0,1,5, 1,2,5, 2,3,5, 3,0,5 };
                _shard.RecalculateNormals();
                _shard.RecalculateBounds();
            }
            var renderer = particles.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Mesh;
            renderer.mesh = _shard;
            var shader = Shader.Find("Standard");
            if (_flesh == null && shader != null && shader.isSupported)
            {
                _flesh = new Material(shader) { name = "Wet flesh", color = new Color(0.44f, 0.028f, 0.045f) };
                _flesh.SetFloat("_Glossiness", 0.78f);
            }
            if (_flesh != null) renderer.sharedMaterial = _flesh;
            var spin = particles.rotationOverLifetime;
            spin.enabled = true;
            spin.z = new ParticleSystem.MinMaxCurve(-11f, 11f);
            var size = particles.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0.65f, 1f, 1f, 0f));
            var collision = particles.collision;
            collision.type = ParticleSystemCollisionType.World;
            collision.collidesWith = LayerMask.GetMask("terrain", "static_solid", "piece");
            collision.bounce = 0.12f;
            collision.dampen = 0.8f;
            collision.enabled = true;
        }

        private static ParticleSystem CreateDroplets(Transform parent)
        {
            var particles = CreateSystem(parent, "Droplets");
            var main = particles.main;
            main.duration = 0.25f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.3f, 0.6f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 2.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.08f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.95f, 0.02f, 0.05f, 1f),
                new Color(0.5f, 0.006f, 0.02f, 1f));
            main.gravityModifier = 1.8f;
            main.maxParticles = 12;

            var emission = particles.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 4, 8) });

            var shape = particles.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 30f;
            shape.radius = 0.05f;

            var size = particles.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.55f));

            var color = particles.colorOverLifetime;
            color.enabled = true;
            color.color = new ParticleSystem.MinMaxGradient(Fade(
                new Color(1f, 0.03f, 0.06f), new Color(0.3f, 0.004f, 0.015f), 0.95f));

            var renderer = particles.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.lengthScale = 1.8f;
            renderer.velocityScale = 0.1f;
            return particles;
        }

        private static ParticleSystem CreateMist(Transform parent)
        {
            var particles = CreateSystem(parent, "Mist");
            var main = particles.main;
            main.duration = 0.2f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.75f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.3f, 1.1f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.16f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.75f, 0.015f, 0.04f, 0.35f),
                new Color(0.35f, 0.004f, 0.02f, 0.25f));
            main.gravityModifier = 0.25f;
            main.maxParticles = 4;

            var emission = particles.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 1, 3) });

            var shape = particles.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.08f;

            var size = particles.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.6f, 1f, 1.6f));

            var color = particles.colorOverLifetime;
            color.enabled = true;
            color.color = new ParticleSystem.MinMaxGradient(Fade(
                new Color(0.8f, 0.02f, 0.05f), new Color(0.25f, 0.003f, 0.012f), 0.6f));

            var renderer = particles.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            return particles;
        }

        private static ParticleSystem CreateSystem(Transform parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var particles = go.AddComponent<ParticleSystem>();
            // Stop before configuring: AddComponent can auto-play, and duration can't change while playing.
            particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = particles.main;
            main.loop = false;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            go.GetComponent<ParticleSystemRenderer>().sharedMaterial = GetMaterial();
            return particles;
        }

        private static Gradient Fade(Color start, Color end, float holdAlpha)
        {
            var gradient = new Gradient();
            gradient.SetKeys(
                new[]
                {
                    new GradientColorKey(start, 0f),
                    new GradientColorKey(end, 1f)
                },
                new[]
                {
                    new GradientAlphaKey(1f, 0f),
                    new GradientAlphaKey(holdAlpha, 0.65f),
                    new GradientAlphaKey(0f, 1f)
                });
            return gradient;
        }

        internal static Material GetMaterial()
        {
            if (_material != null || _materialResolved) return _material;
            _materialResolved = true;

            Material source = null;
            foreach (string prefab in SourcePrefabs)
            {
                source = FindParticleMaterial(prefab);
                if (source != null) break;
            }
            if (source != null)
            {
                _material = new Material(source) { name = "Vampirizm blood droplets" };
            }
            else
            {
                Shader shader = Shader.Find("Sprites/Default");
                if (shader != null && shader.isSupported)
                    _material = new Material(shader) { name = "Vampirizm blood droplets" };
            }

            if (_material != null)
                Plugin.LogInfo($"Blood splash material ready: {(source != null ? source.name : "fallback")}, shader={_material.shader.name}");
            else
                Plugin.Warn("Blood splash material unavailable: no vanilla particle material or supported fallback shader.");
            return _material;
        }

        private static Material FindParticleMaterial(string prefabName)
        {
            GameObject prefab = PrefabManager.Instance.GetPrefab(prefabName);
            if (prefab == null) return null;
            foreach (var renderer in prefab.GetComponentsInChildren<ParticleSystemRenderer>(true))
            {
                Material material = renderer.sharedMaterial;
                if (material == null || material.shader == null || !material.shader.isSupported) continue;
                if (material.name.IndexOf("slime", System.StringComparison.OrdinalIgnoreCase) >= 0) continue;
                return material;
            }
            return null;
        }
    }
}
