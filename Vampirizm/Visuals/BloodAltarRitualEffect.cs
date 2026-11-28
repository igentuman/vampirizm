using UnityEngine;
using Vampirizm.Abilities;
using Vampirizm.Core;

namespace Vampirizm.Building
{
    internal sealed class BloodAltarRitualEffect : MonoBehaviour
    {
        private Player _player;
        private Transform _rig;
        private Transform _chest;
        private Vector3 _original;
        private Vector3 _anchor;
        private Vector3 _root;
        private BloodAltarState _offer;
        private bool _active;
        private bool _flash;
        private string _seen;
        private ParticleSystem _motes;
        private Light _light;
        private BloodAltarRitualVisuals _visuals;
        private BloodAltarRitualAnimation _animation;
        private readonly ParticleSystem.Particle[] _particles = new ParticleSystem.Particle[100];
        internal static bool IsPlaying(Player player) => player != null && player.GetComponent<BloodAltarRitualEffect>()?._active == true;
        internal static bool Locked => IsPlaying(Player.m_localPlayer);
        internal static void Cancel(Player player) => player?.GetComponent<BloodAltarRitualEffect>()?.Cleanup();
        internal static void Observe(BloodAltarInteraction altar, BloodAltarState offer)
        {
            if (ZNet.instance == null) return;
            double elapsed = ZNet.instance.GetTimeSeconds() - offer.StartedAt;
            if (elapsed < -BloodAltarTransaction.StartDelaySeconds || elapsed >= offer.Ritual.Duration) return;
            var player = BloodAltarInteraction.Recipient(offer.Recipient);
            if (player == null || player.IsDead() || player.IsTeleporting()) return;
            var effect = player.GetComponent<BloodAltarRitualEffect>() ?? player.gameObject.AddComponent<BloodAltarRitualEffect>();
            if (effect._seen == offer.RitualId) return;
            effect.Begin(player, altar.transform.position, offer);
        }
        private void Begin(Player player, Vector3 anchor, BloodAltarState offer)
        {
            Cleanup();
            _seen = offer.RitualId; _player = player; _offer = offer; _anchor = anchor;
            if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
            {
                float elapsed = (float)(ZNet.instance.GetTimeSeconds() - offer.StartedAt);
                _visuals = new BloodAltarRitualVisuals(anchor, offer.RitualId, elapsed, offer.Ritual);
            }
        }
        private void StartRitual(float elapsed)
        {
            _root = _player.transform.position;
            var controller = _player.GetComponent<VampireController>();
            controller?.Drain?.End(); controller?.Dash?.End(); controller?.BatForm?.End(false);
            controller?.Invisibility?.End(false); controller?.BloodRage?.End(); controller?.Orb?.End(false);
            _rig = _player.transform.Find("Visual");
            if (_rig != null) _original = _rig.localPosition;
            _active = true;
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            _flash = elapsed > _offer.Ritual.StrikeAt + .32f;
            var animator = _player.GetComponentInChildren<Animator>();
            _animation = new BloodAltarRitualAnimation(animator);
            if (animator != null && animator.isHuman) _chest = animator.GetBoneTransform(HumanBodyBones.Chest);
            var go = new GameObject("VampirizmAltarMotes");
            go.transform.position = _anchor + Vector3.up;
            _motes = go.AddComponent<ParticleSystem>();
            _motes.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = _motes.main; main.loop = true; main.startLifetime = 1.2f; main.startSpeed = .3f;
            main.startSize = new ParticleSystem.MinMaxCurve(.04f, .09f); main.startColor = new Color(.8f, .005f, .04f);
            main.maxParticles = 100; main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = _motes.emission; emission.rateOverTime = 45;
            var shape = _motes.shape; shape.shapeType = ParticleSystemShapeType.Circle; shape.radius = .65f; shape.rotation = new Vector3(90, 0, 0);
            _motes.GetComponent<ParticleSystemRenderer>().sharedMaterial = BloodSplashEffect.GetMaterial();
            var glow = new GameObject("Ritual glow");
            glow.transform.SetParent(go.transform, false);
            _light = glow.AddComponent<Light>(); _light.color = new Color(1, .01f, .05f); _light.range = 7;
            _light.shadows = LightShadows.None;
            _motes.Play();
            if (elapsed < _offer.Ritual.ChargeSeconds)
                EffectSpawner.SpawnLocalSound("sfx_greydwarf_shaman_heal", _anchor, .6f);
        }
        private void Update() => _animation?.Restore();
        private void LateUpdate()
        {
            if (_offer == null) return;
            if (_player == null || _player.IsDead() || _player.IsTeleporting() || ZNet.instance == null ||
                (_active && (_player.transform.position - _root).sqrMagnitude > 4) ||
                (_player == Player.m_localPlayer && VampireController.Local?.IsActiveVampire != true)) { Cleanup(); return; }
            float t = (float)(ZNet.instance.GetTimeSeconds() - _offer.StartedAt);
            var r = _offer.Ritual;
            if (t < -BloodAltarTransaction.StartDelaySeconds || t >= r.Duration) { Cleanup(); return; }
            if (t < 0)
            {
                _visuals?.Update(t, r, _anchor + Vector3.up, 0f, 0f);
                return;
            }
            if (!_active) StartRitual(t);
            float rise = Mathf.SmoothStep(0, 1, (t - r.ChargeSeconds) / r.LiftSeconds);
            float fall = Mathf.SmoothStep(0, 1, (t - r.StrikeAt) / r.SettleSeconds);
            if (_rig != null) _rig.localPosition = _original + Vector3.up * (r.ModelLiftM * rise * (1 - fall));
            _animation?.Apply(t, r);
            Vector3 target = _chest != null ? _chest.position : _player.transform.position + Vector3.up * (1.3f + r.ModelLiftM * rise * (1 - fall));
            float lightning = _visuals?.Update(t, r, target, rise, fall) ?? 0f;
            if (_light != null)
            {
                float heartbeat = .85f + .15f * Mathf.Sin(t * (8f + rise * 5f));
                float strikeFlash = t >= r.StrikeAt ? 10f * Mathf.Clamp01(1f - (t - r.StrikeAt) / .4f) : 0f;
                _light.intensity = (1 + rise * 3) * (1 - fall) * heartbeat + lightning + strikeFlash;
                _light.color = Color.Lerp(new Color(1f, .01f, .05f), new Color(1f, .55f, .7f), lightning / 9f);
                _light.transform.position = Vector3.Lerp(_anchor + Vector3.up, target, rise);
            }
            if (_motes != null)
            {
                int count = _motes.GetParticles(_particles);
                for (int i = 0; i < count; i++)
                    _particles[i].velocity = (target - _particles[i].position) * (t >= r.ChargeSeconds + r.LiftSeconds ? 5f : 1.5f) + Vector3.Cross(Vector3.up, target - _particles[i].position) * 2;
                _motes.SetParticles(_particles, count);
            }
            if (!_flash && t >= r.StrikeAt)
            {
                _flash = true;
                if (_motes != null && t - r.StrikeAt < .32f)
                {
                    BloodSplashEffect.PlayRitual(target);
                    EffectSpawner.SpawnLocalSound("sfx_perfectblock", target, .8f);
                }
            }
        }
        private void Cleanup()
        {
            _animation?.Destroy();
            _animation = null;
            if (_active && _rig != null) _rig.localPosition = _original;
            _active = false; _rig = null; _chest = null; _flash = false;
            if (_motes != null) Destroy(_motes.gameObject);
            _visuals?.Destroy();
            _visuals = null;
            _motes = null; _light = null; _offer = null; _player = null;
        }
        private void OnDisable() => Cleanup();
        private void OnDestroy() => Cleanup();
    }
}
