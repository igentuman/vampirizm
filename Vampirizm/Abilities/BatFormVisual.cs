using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Vampirizm.Audio;

namespace Vampirizm.Abilities
{
    internal sealed class BatFormVisual
    {
        internal const float Duration = 2f;
        private const float WarningDuration = 1f;
        private const float SpreadDuration = 0.6f;
        private readonly Player _player;
        private readonly BatFormArmPose _arms;
        private readonly List<Renderer> _renderers = new List<Renderer>();
        private readonly HashSet<Renderer> _hiddenRenderers = new HashSet<Renderer>();
        private GameObject _humanVisual;
        private GameObject _batVisual;
        private GameObject _warning;
        private GameObject _splash;
        private Animator _humanAnimator;
        private AnimatorCullingMode _humanCullingMode;
        private float _startedAt;
        private bool _humanHidden;
        private bool _showBat;
        private bool _targetBat;
        private bool _animating;
        private bool _revealed;

        internal BatFormVisual(Player player)
        {
            _player = player;
            _arms = new BatFormArmPose(player);
        }

        internal static float RevealAt(bool bat)
            => bat ? WarningDuration + SpreadDuration : Duration - SpreadDuration;

        internal void Begin(bool bat, float elapsed)
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return;
            _arms.Restore();
            StopEffect(ref _warning);
            StopEffect(ref _splash);
            _targetBat = bat;
            _startedAt = Time.time - elapsed;
            _animating = elapsed < Duration;
            _revealed = elapsed >= RevealAt(bat);
            SetModel(_revealed ? bat : !bat);
            if (elapsed < WarningDuration)
            {
                AudioClip clip = EmbeddedSounds.GetClip("BAT_TRANSFORM");
                if (clip != null) EffectSpawner.SpawnLocalSound("sfx_bat_alerted", _player.GetCenterPoint(), 1f, clip);
                _warning = PlayEffect(true, WarningDuration - elapsed);
            }
        }

        internal bool HasModel(bool bat) => _showBat == bat;

        internal void SetImmediate(bool bat)
        {
            Reset();
            if (bat && SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null) SetModel(true);
        }

        // Returns true on the frame the splash and model swap occur.
        internal bool Update()
        {
            _arms.Restore();
            bool reveal = false;
            if (_animating)
            {
                float elapsed = Time.time - _startedAt;
                float revealAt = RevealAt(_targetBat);
                if (!_revealed && elapsed >= revealAt)
                {
                    _revealed = true;
                    StopEffect(ref _warning);
                    SetModel(_targetBat);
                    _splash = PlayEffect(false, 0.9f);
                    reveal = true;
                }

                if (_targetBat && elapsed >= WarningDuration && !_revealed)
                    _arms.Apply((elapsed - WarningDuration) / SpreadDuration);
                else if (!_targetBat && _revealed && elapsed < Duration)
                    _arms.Apply((Duration - elapsed) / SpreadDuration);

                if (elapsed >= Duration) _animating = false;
            }

            if (_showBat && _batVisual != null && _humanVisual != null) HideHuman();
            return reveal;
        }

        private void SetModel(bool bat)
        {
            if (_showBat == bat) return;
            _showBat = bat;
            if (bat)
            {
                _batVisual = CreateBatVisual();
                if (_batVisual == null) return;
                _humanVisual = _player.GetVisual();
                if (_humanVisual == null) return;
                _humanAnimator = _humanVisual.GetComponentInChildren<Animator>(true);
                HideHuman();
                return;
            }

            ShowHuman();
            if (_batVisual != null)
            {
                _batVisual.SetActive(false);
                Object.Destroy(_batVisual);
            }
            _batVisual = _humanVisual = null;
            _humanAnimator = null;
        }

        private void HideHuman()
        {
            if (!_humanHidden)
            {
                _humanHidden = true;
                if (_humanAnimator != null)
                {
                    _humanCullingMode = _humanAnimator.cullingMode;
                    _humanAnimator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                }
            }

            // Equipment can add renderers while the player is in bat form.
            _humanVisual.GetComponentsInChildren(true, _renderers);
            foreach (Renderer renderer in _renderers)
            {
                if (renderer == null || renderer.forceRenderingOff) continue;
                _hiddenRenderers.Add(renderer);
                renderer.forceRenderingOff = true;
            }
        }

        private void ShowHuman()
        {
            if (!_humanHidden) return;
            foreach (Renderer renderer in _hiddenRenderers)
            {
                if (renderer != null) renderer.forceRenderingOff = false;
            }
            _hiddenRenderers.Clear();
            _renderers.Clear();
            if (_humanAnimator != null) _humanAnimator.cullingMode = _humanCullingMode;
            _humanHidden = false;
        }

        internal void Reset()
        {
            _arms.Restore();
            SetModel(false);
            StopEffect(ref _warning);
            StopEffect(ref _splash);
            _animating = false;
        }

        private static void StopEffect(ref GameObject effect)
        {
            if (effect == null) return;
            effect.SetActive(false);
            Object.Destroy(effect);
            effect = null;
        }

        private GameObject PlayEffect(bool warning, float lifetime)
        {
            Material smoke = SmokeParticleMaterial.GetMaterial();
            Material sparks = warning ? null : Visuals.BloodRageActivationEffect.SmokeMaterial(BloodSplashEffect.GetMaterial());
            if (smoke == null && sparks == null) return null;

            var root = new GameObject(warning ? "VampirizmBatWarning" : "VampirizmBatSplash");
            root.transform.SetParent(_player.transform, false);
            root.transform.position = _player.GetCenterPoint();
            if (smoke != null) CreateParticles(root.transform, smoke, true, warning, lifetime);
            if (sparks != null) CreateParticles(root.transform, sparks, false, false, lifetime);
            Object.Destroy(root, warning ? lifetime + 0.55f : lifetime);
            return root;
        }

        private static void CreateParticles(Transform parent, Material material, bool smoke, bool warning, float lifetime)
        {
            var root = new GameObject(smoke ? "Smoke" : "Sparks");
            root.transform.SetParent(parent, false);
            var particles = root.AddComponent<ParticleSystem>();
            particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = particles.main;
            main.duration = lifetime;
            main.loop = false;
            main.playOnAwake = false;
            main.simulationSpace = warning ? ParticleSystemSimulationSpace.Local : ParticleSystemSimulationSpace.World;
            main.startLifetime = warning ? new ParticleSystem.MinMaxCurve(0.35f, 0.55f) : new ParticleSystem.MinMaxCurve(0.42f, 0.9f);
            main.startSpeed = warning ? new ParticleSystem.MinMaxCurve(0.12f, 0.45f)
                : smoke ? new ParticleSystem.MinMaxCurve(0.85f, 2.4f) : new ParticleSystem.MinMaxCurve(2.4f, 6f);
            main.startSize = warning ? new ParticleSystem.MinMaxCurve(0.48f, 0.86f)
                : smoke ? new ParticleSystem.MinMaxCurve(0.9f, 1.65f) : new ParticleSystem.MinMaxCurve(0.08f, 0.2f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = warning
                ? new ParticleSystem.MinMaxGradient(new Color(0.38f, 0.12f, 0.49f), new Color(0.74f, 0.3f, 0.57f))
                : smoke
                    ? new ParticleSystem.MinMaxGradient(new Color(0.17f, 0.06f, 0.22f, 0.82f), new Color(0.49f, 0.19f, 0.38f, 0.86f))
                    : new ParticleSystem.MinMaxGradient(new Color(0.95f, 0.06f, 0.23f), new Color(1f, 0.53f, 0.38f));
            main.gravityModifier = smoke ? -0.07f : 0.15f;
            main.maxParticles = 100;
            var emission = particles.emission;
            emission.rateOverTime = warning ? 65f : 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)(warning ? 24 : smoke ? 44 : 96)) });
            var shape = particles.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = warning ? 0.67f : 0.32f;
            if (warning)
            {
                var velocity = particles.velocityOverLifetime;
                velocity.orbitalY = 2.6f;
                velocity.enabled = true;
            }
            var size = particles.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, smoke ? 0.68f : 1f, 1f, smoke ? 1.7f : 0.25f));
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                warning
                    ? new[] { new GradientAlphaKey(0.85f, 0f), new GradientAlphaKey(1f, 0.08f),
                        new GradientAlphaKey(0.95f, 0.65f), new GradientAlphaKey(0f, 1f) }
                    : new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.1f),
                        new GradientAlphaKey(0.64f, 0.45f), new GradientAlphaKey(0f, 1f) });
            var color = particles.colorOverLifetime;
            color.enabled = true;
            color.color = new ParticleSystem.MinMaxGradient(gradient);
            var renderer = root.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.renderMode = smoke ? ParticleSystemRenderMode.Billboard : ParticleSystemRenderMode.Stretch;
            renderer.lengthScale = 1.3f;
            renderer.velocityScale = 0.09f;
            renderer.sortMode = ParticleSystemSortMode.Distance;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            particles.Play();
        }

        private GameObject CreateBatVisual()
        {
            if (ZNetScene.instance == null) return null;
            GameObject prefab = ZNetScene.instance.GetPrefab("Bat");
            GameObject source = FindVisual(prefab);
            if (source == null)
            {
                foreach (GameObject candidate in ZNetScene.instance.m_prefabs)
                {
                    if (candidate == null || candidate == prefab ||
                        candidate.name.IndexOf("bat", System.StringComparison.OrdinalIgnoreCase) < 0) continue;
                    source = FindVisual(candidate);
                    if (source != null)
                    {
                        Plugin.Warn($"Bat form: using creature prefab '{candidate.name}' for the bat visual.");
                        break;
                    }
                }
            }
            if (source == null)
            {
                string prefabName = prefab != null ? prefab.name : "<missing>";
                Plugin.Warn($"Bat form: no visual model found (Bat prefab: {prefabName}). Flight will retain the player model.");
                return null;
            }
            GameObject visual = Object.Instantiate(source, _player.transform);
            visual.name = "VampirizmBatVisual";
            visual.transform.localPosition = Vector3.zero;
            visual.transform.localRotation = Quaternion.identity;
            visual.transform.localScale *= 2f;
            SetLayerRecursively(visual.transform, _player.gameObject.layer);
            visual.SetActive(true);
            foreach (Collider collider in visual.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
            foreach (Rigidbody rigidbody in visual.GetComponentsInChildren<Rigidbody>(true)) Object.Destroy(rigidbody);
            foreach (Animator animator in visual.GetComponentsInChildren<Animator>(true))
            {
                animator.enabled = true;
                animator.applyRootMotion = false;
                animator.keepAnimatorStateOnDisable = true;
                foreach (AnimatorControllerParameter parameter in animator.parameters)
                {
                    if (parameter.type == AnimatorControllerParameterType.Bool && parameter.name == "flying")
                        animator.SetBool(parameter.nameHash, true);
                }
            }
            return visual;
        }

        private static GameObject FindVisual(GameObject prefab)
        {
            if (prefab == null) return null;
            Character character = prefab.GetComponent<Character>();
            GameObject visual = character != null ? character.GetVisual() : null;
            if (visual != null) return visual;
            foreach (Transform child in prefab.GetComponentsInChildren<Transform>(true))
            {
                if (child != prefab.transform && child.name == "Visual") return child.gameObject;
            }
            return null;
        }

        private static void SetLayerRecursively(Transform transform, int layer)
        {
            transform.gameObject.layer = layer;
            foreach (Transform child in transform) SetLayerRecursively(child, layer);
        }

    }
}
