using UnityEngine;
using UnityEngine.Rendering;
using Vampirizm.Abilities;

namespace Vampirizm.Visuals
{
    internal sealed class BloodRagePowerPulse : MonoBehaviour
    {
        private const float Duration = 0.55f;
        private LineRenderer _ring;
        private Light _light;
        private float _began, _radius, _power, _shake;

        internal static void Play(Vector3 position, float radius, float power, float delay = 0f, float shake = 0f)
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return;
            Material material = BloodRageActivationEffect.SmokeMaterial(BloodSplashEffect.GetMaterial());
            if (material == null) return;
            var root = new GameObject("BloodRagePressureWave");
            root.transform.position = position;
            var pulse = root.AddComponent<BloodRagePowerPulse>();
            pulse._began = Time.time + delay;
            pulse._radius = radius;
            pulse._power = power;
            pulse._shake = shake;
            pulse._ring = root.AddComponent<LineRenderer>();
            pulse._ring.sharedMaterial = material;
            pulse._ring.useWorldSpace = false;
            pulse._ring.loop = true;
            pulse._ring.positionCount = 64;
            pulse._ring.shadowCastingMode = ShadowCastingMode.Off;
            pulse._ring.receiveShadows = false;
            pulse._ring.generateLightingData = true;
            pulse._ring.enabled = false;
            pulse._light = root.AddComponent<Light>();
            pulse._light.type = LightType.Point;
            pulse._light.color = new Color(1f, 0.025f, 0.055f);
            pulse._light.range = radius * 2f;
            pulse._light.shadows = LightShadows.None;
            pulse._light.intensity = 0f;
            Destroy(root, delay + Duration);
        }

        private void Update()
        {
            float t = (Time.time - _began) / Duration;
            if (t < 0f) return;
            if (_shake > 0f)
            {
                if (GameCamera.instance != null) GameCamera.instance.AddShake(transform.position, 12f, _shake, false);
                _shake = 0f;
            }
            t = Mathf.Clamp01(t);
            float radius = Mathf.Lerp(0.18f, _radius, 1f - (1f - t) * (1f - t));
            float fade = (1f - t) * (1f - t);
            _ring.enabled = true;
            _ring.widthMultiplier = Mathf.Lerp(0.16f, 0.015f, t) * _power;
            _ring.startColor = _ring.endColor = new Color(1.7f, 0.04f, 0.12f, fade * 0.8f);
            for (int i = 0; i < 64; i++)
            {
                float angle = i * Mathf.PI * 2f / 64f;
                _ring.SetPosition(i, new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius));
            }
            _light.intensity = fade * 2.5f * _power;
        }
    }
}
