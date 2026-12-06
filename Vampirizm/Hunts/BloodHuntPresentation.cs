using System.Collections.Generic;
using UnityEngine;
using Vampirizm.Abilities;
using Vampirizm.Items;
using Vampirizm.Visuals;

namespace Vampirizm.Hunts
{
    internal static class BloodHuntPresentation
    {
        private const string EffectName = "VampirizmBloodHunt";
        private const float TrackHeight = 1.25f;
        private static readonly int EffectHash = EffectName.GetStableHashCode();
        private static StatusEffect _effect;
        private static Minimap _map;
        private static Minimap.PinData _area, _pin;
        private static string _attempt;
        private static ParticleSystem _tracks;
        private static Material _trackMaterial;
        private static Texture2D _trackTexture;
        private static readonly List<Vector3> PendingTrail = new List<Vector3>();
        private static int _trailOffset;
        private static float _nextTrail;

        internal static void Tick(Player player)
        {
            var state = BloodHuntClient.Here ? BloodHuntClient.Current : null;
            if (state?.Phase == HuntPhase.Finished) state = null;

            Prepare(state);

            var effects = player.GetSEMan();
            if (state?.Phase != HuntPhase.Active || player.IsDead())
            {
                if (effects.HaveStatusEffect(EffectHash)) effects.RemoveStatusEffect(EffectHash, quiet: true);
                return;
            }

            if (!player.IsTeleporting()) ShowLoadedTrail();

            if (_effect == null)
            {
                _effect = ScriptableObject.CreateInstance<StatusEffect>();
                _effect.name = EffectName;
                _effect.m_name = "$vampirizm_hunt_title";
                _effect.m_icon = ItemVisuals.LoadIcon("blood_altar");
                _effect.hideFlags = HideFlags.HideAndDontSave;
            }
            var effect = effects.GetStatusEffect(EffectHash) ?? effects.AddStatusEffect(_effect);
            if (effect == null) return;
            effect.m_ttl = Mathf.Max(0.1f, BloodHuntClient.Remaining);
            effect.SetDuration(0f);
            effect.m_tooltip = BloodHuntClient.Text("progress", state.Kills.ToString(), state.Definition.Count.ToString());
        }

        internal static void Track(string attempt, Vector3 surface)
        {
            if (!IsCurrent(attempt)) return;
            Prepare(BloodHuntClient.Current);
            EmitTrack(surface);
        }

        internal static int TrailOffset(string attempt) => _attempt == attempt ? _trailOffset : 0;

        internal static void ReceiveTrail(string attempt, ZPackage points)
        {
            if (!IsCurrent(attempt) || points.Size() < 8) return;
            Prepare(BloodHuntClient.Current);
            int offset = points.ReadInt();
            int count = points.ReadInt();
            if (offset != _trailOffset || count < 1 || count > BloodHuntNetwork.TrailBatchSize ||
                points.Size() != 8 + count * 8) return;
            for (int i = 0; i < count; i++)
                PendingTrail.Add(new Vector3(points.ReadSingle(), 0f, points.ReadSingle()));
            _trailOffset += count;
        }

        private static bool IsCurrent(string attempt) => BloodHuntClient.Here &&
            BloodHuntClient.Current.Phase == HuntPhase.Active && attempt == BloodHuntClient.Current.Id;

        private static void ShowLoadedTrail()
        {
            if (Time.unscaledTime < _nextTrail || PendingTrail.Count == 0 || ZoneSystem.instance == null) return;
            _nextTrail = Time.unscaledTime + 0.25f;
            for (int i = PendingTrail.Count - 1; i >= 0; i--)
            {
                Vector3 point = PendingTrail[i];
                if (!ZoneSystem.instance.IsZoneLoaded(point)) continue;
                if (BloodHuntTerrain.Ground(point, out var surface, out float depth) && depth < 0f)
                    EmitTrack(surface);
                PendingTrail[i] = PendingTrail[PendingTrail.Count - 1];
                PendingTrail.RemoveAt(PendingTrail.Count - 1);
            }
        }

        private static void Prepare(HuntSnapshot state)
        {
            if (_attempt == state?.Id && _map == Minimap.instance) return;
            Reset();
            _map = Minimap.instance;
            _attempt = state?.Id;
            if (state == null || _map == null) return;
            _area = _map.AddPin(state.Center, Minimap.PinType.EventArea, "", false, false);
            _area.m_worldSize = BloodHuntTerrain.Radius * 2f;
            _pin = _map.AddPin(state.Center, Minimap.PinType.RandomEvent, BloodHuntClient.Title(state.Definition), false, false);
            _pin.m_animate = true;
            _pin.m_doubleSize = true;
        }

        private static void EmitTrack(Vector3 surface)
        {
            if (_tracks == null)
            {
                var material = GetTrackMaterial();
                if (material == null) return;
                _tracks = new GameObject("Vampirizm blood tracks").AddComponent<ParticleSystem>();
                _tracks.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = _tracks.main;
                main.loop = true;
                main.startLifetime = 90f;
                main.startSpeed = 0f;
                main.startSize3D = true;
                main.startSizeX = 0.66f;
                main.startSizeY = TrackHeight;
                main.startSizeZ = 1f;
                main.startColor = new Color(1f, 0.18f, 0.22f, 0.55f);
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.useUnscaledTime = true;
                main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
                main.maxParticles = 2400;
                var emission = _tracks.emission;
                emission.enabled = false;
                var shape = _tracks.shape;
                shape.enabled = false;
                var fade = _tracks.colorOverLifetime;
                fade.enabled = true;
                var gradient = new Gradient();
                gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                    new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(0.82f, 0.65f), new GradientAlphaKey(0, 1) });
                fade.color = gradient;
                var renderer = _tracks.GetComponent<ParticleSystemRenderer>();
                renderer.sharedMaterial = material;
                renderer.renderMode = ParticleSystemRenderMode.VerticalBillboard;
                _tracks.Play();
            }

            _tracks.Emit(new ParticleSystem.EmitParams
            {
                position = surface + Vector3.up * (TrackHeight * 0.5f + 0.05f)
            }, 1);
        }

        private static Material GetTrackMaterial()
        {
            if (_trackMaterial != null) return _trackMaterial;
            Shader spriteShader = Shader.Find("Sprites/Default");
            if (spriteShader != null && spriteShader.isSupported)
                _trackMaterial = new Material(spriteShader);
            else
            {
                var source = BloodSplashEffect.GetMaterial();
                if (source == null) return null;
                _trackMaterial = new Material(source);
                BloodRageEffectMaterial.Configure(_trackMaterial);
            }
            _trackMaterial.name = "Vampirizm blood trail";
            const int width = 32, height = 64;
            _trackTexture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = "Vampirizm blood trail",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var pixels = new Color[width * height];
            for (int y = 0; y < height; y++)
            {
                float v = y / (height - 1f);
                float ends = Mathf.SmoothStep(0f, 1f, v * 8f) * Mathf.SmoothStep(0f, 1f, (1f - v) * 4f);
                for (int x = 0; x < width; x++)
                {
                    float edge = 1f - Mathf.Abs(x / (width - 1f) * 2f - 1f);
                    float sides = Mathf.Pow(Mathf.SmoothStep(0f, 1f, edge), 1.25f);
                    pixels[y * width + x] = new Color(1f, 1f, 1f, sides * ends);
                }
            }
            _trackTexture.SetPixels(pixels);
            _trackTexture.Apply(false, true);
            _trackMaterial.mainTexture = _trackTexture;
            _trackMaterial.mainTextureScale = Vector2.one;
            _trackMaterial.mainTextureOffset = Vector2.zero;
            return _trackMaterial;
        }

        internal static void Reset()
        {
            if (_map != null)
            {
                if (_area != null) _map.RemovePin(_area);
                if (_pin != null) _map.RemovePin(_pin);
            }
            if (_tracks != null) Object.Destroy(_tracks.gameObject);
            if (_trackMaterial != null) Object.Destroy(_trackMaterial);
            if (_trackTexture != null) Object.Destroy(_trackTexture);
            PendingTrail.Clear();
            _trailOffset = 0;
            _nextTrail = 0f;
            _area = _pin = null;
            _map = null;
            _attempt = null;
            _tracks = null;
            _trackMaterial = null;
            _trackTexture = null;
        }
    }
}
