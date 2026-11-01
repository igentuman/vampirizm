using UnityEngine;
using UnityEngine.Rendering;
using Vampirizm.Abilities;
using Vampirizm.Configuration;
using Vampirizm.Visuals;

namespace Vampirizm.Building
{
    internal sealed class BloodAltarRitualVisuals
    {
        private readonly GameObject _root;
        private readonly LineRenderer[] _rings = new LineRenderer[2];
        private readonly LineRenderer[] _bolts = new LineRenderer[3];
        private readonly LineRenderer[] _branches = new LineRenderer[3];
        private readonly LineRenderer _shockwave;
        private readonly ParticleSystem _sparks;
        private readonly float _seed;
        private bool _thunder;
        private const float BoltLifetime = .32f;

        internal BloodAltarRitualVisuals(Vector3 anchor, string ritualId, float elapsed, AltarRitualConfig ritual)
        {
            _root = new GameObject("VampirizmAltarStorm");
            _root.transform.position = anchor;
            // Stable across peers without touching Unity's shared random generator.
            uint hash = 17;
            foreach (char c in ritualId) hash = unchecked(hash * 31 + c);
            _seed = hash % 1000 * .01f;
            _thunder = elapsed > ritual.StrikeAt + BoltLifetime;
            Material material = BloodRageActivationEffect.SmokeMaterial(BloodSplashEffect.GetMaterial());
            for (int i = 0; i < _rings.Length; i++) _rings[i] = CreateLine("Blood circle " + i, material, true);
            for (int i = 0; i < _bolts.Length; i++)
            {
                _bolts[i] = CreateLine("Lightning " + i, material, false);
                _branches[i] = CreateLine("Lightning branch " + i, material, false);
            }
            _shockwave = CreateLine("Sacrifice shockwave", material, true);
            _sparks = CreateSparks(material, elapsed < 0f);
        }

        internal float Update(float elapsed, AltarRitualConfig ritual, Vector3 chest, float rise, float fall)
        {
            bool preparing = elapsed < 0f;
            var emission = _sparks.emission;
            emission.rateOverTime = preparing ? 50f : (18f + rise * 42f) * (1f - fall);
            SetSparkMotion(_sparks, preparing);
            if (preparing) return 0f;

            float charge = Mathf.Clamp01(elapsed / ritual.ChargeSeconds);
            float glow = charge * (1f - fall);
            for (int i = 0; i < _rings.Length; i++)
            {
                float angle = elapsed * (i == 0 ? .7f : -.5f) + _seed;
                DrawRing(_rings[i], 1.25f + i * .38f, angle, .08f + i * .025f,
                    new Color(1.5f, .025f, .12f, glow * (.55f + rise * .25f)), .035f + rise * .025f, true);
            }
            Vector3 target = chest - _root.transform.position;
            float flash = 0f;
            for (int i = 0; i < _bolts.Length; i++)
            {
                float start = ritual.StrikeAt * (.42f + i * .23f);
                float age = elapsed - start;
                bool impact = elapsed >= ritual.StrikeAt;
                if (impact) age = elapsed - ritual.StrikeAt - i * .065f;
                float strength = age >= 0f && age < BoltLifetime ? 1f - age / BoltLifetime : 0f;
                _bolts[i].enabled = _branches[i].enabled = strength > 0f;
                if (strength <= 0f) continue;

                float flicker = .65f + .35f * Mathf.Abs(Mathf.Sin(Mathf.Floor(age * 30f) * 7.1f + i));
                strength *= flicker;
                float angle = _seed + i * Mathf.PI * 2f / 3f;
                Vector3 source = impact
                    ? target + new Vector3(Mathf.Cos(angle) * 2f, 6f + i, Mathf.Sin(angle) * 2f)
                    : new Vector3(Mathf.Cos(angle) * 1.1f, 1f, Mathf.Sin(angle) * 1.1f);
                DrawBolt(_bolts[i], source, target, i, age, strength, impact ? .07f : .035f);
                Vector3 fork = _bolts[i].GetPosition(5);
                Vector3 tip = Vector3.Lerp(source, target, .75f) + new Vector3(Mathf.Cos(angle), .4f, Mathf.Sin(angle));
                DrawBolt(_branches[i], fork, tip, i + 4, age, strength * .65f, impact ? .035f : .018f);
                flash = Mathf.Max(flash, strength * (impact ? 9f : 2f));
            }

            float sinceStrike = elapsed - ritual.StrikeAt;
            _shockwave.enabled = sinceStrike >= 0f && sinceStrike < .65f;
            if (_shockwave.enabled)
            {
                float progress = sinceStrike / .65f;
                DrawRing(_shockwave, Mathf.Lerp(.35f, 4f, progress), 0f, .12f,
                    new Color(2f, .12f, .25f, 1f - progress), .12f * (1f - progress), false);
            }
            if (!_thunder && sinceStrike >= 0f)
            {
                _thunder = true;
                if (sinceStrike < BoltLifetime)
                    EffectSpawner.SpawnLocalSound("sfx_staffthunderblood_thunder", _root.transform.position, .65f);
            }
            return flash;
        }

        internal void Destroy() => Object.Destroy(_root);

        private LineRenderer CreateLine(string name, Material material, bool loop)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_root.transform, false);
            var line = go.AddComponent<LineRenderer>();
            line.sharedMaterial = material;
            line.useWorldSpace = false;
            line.loop = loop;
            line.positionCount = loop ? 96 : 13;
            line.enabled = false;
            line.generateLightingData = true;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.textureMode = LineTextureMode.Stretch;
            return line;
        }

        private static void DrawRing(LineRenderer line, float radius, float rotation, float height, Color color, float width, bool rippled)
        {
            line.enabled = color.a > .001f;
            line.startColor = line.endColor = color;
            line.startWidth = line.endWidth = width;
            for (int i = 0; i < line.positionCount; i++)
            {
                float angle = i * Mathf.PI * 2f / line.positionCount;
                float r = radius + (rippled ? .065f * Mathf.Sin(angle * 12f + rotation * 3f) : 0f);
                line.SetPosition(i, new Vector3(Mathf.Cos(angle + rotation) * r, height, Mathf.Sin(angle + rotation) * r));
            }
        }

        private void DrawBolt(LineRenderer line, Vector3 start, Vector3 end, int index, float age, float strength, float width)
        {
            float jitter = Mathf.Floor(age * 30f) + _seed + index * 13f;
            line.startColor = new Color(1.5f, .025f, .15f, strength);
            line.endColor = new Color(3f, 1.1f, 1.5f, strength);
            line.startWidth = width * strength;
            line.endWidth = width * strength * .4f;
            for (int i = 0; i < line.positionCount; i++)
            {
                float t = i / (float)(line.positionCount - 1);
                float envelope = Mathf.Sin(t * Mathf.PI) * .35f;
                Vector3 noise = new Vector3(Mathf.Sin(jitter + i * 4.7f), Mathf.Sin(jitter * 1.3f + i * 8.1f), Mathf.Cos(jitter + i * 5.3f));
                line.SetPosition(i, Vector3.Lerp(start, end, t) + noise * envelope);
            }
        }

        private ParticleSystem CreateSparks(Material material, bool preparing)
        {
            var go = new GameObject("Rising ritual embers");
            go.transform.SetParent(_root.transform, false);
            go.transform.localPosition = Vector3.up * .15f;
            var particles = go.AddComponent<ParticleSystem>();
            particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = particles.main;
            main.loop = true;
            main.playOnAwake = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(.6f, 1.2f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(.025f, .065f);
            main.startColor = new Color(2f, .04f, .12f);
            main.maxParticles = 96;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            var shape = particles.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.rotation = new Vector3(90f, 0f, 0f);
            shape.radius = 1.4f;
            shape.radiusThickness = .15f;
            SetSparkMotion(particles, preparing);
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, .15f), new GradientAlphaKey(0f, 1f) });
            var color = particles.colorOverLifetime;
            color.enabled = true;
            color.color = new ParticleSystem.MinMaxGradient(fade);
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            particles.Play();
            return particles;
        }

        private static void SetSparkMotion(ParticleSystem particles, bool preparing)
        {
            var velocity = particles.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.Local;
            velocity.x = 0f; velocity.y = preparing ? .1f : 1.8f; velocity.z = 0f;
            velocity.orbitalX = 0f; velocity.orbitalY = preparing ? 5f : 2f; velocity.orbitalZ = 0f;
            velocity.radial = preparing ? 0f : -.65f;
        }
    }
}
