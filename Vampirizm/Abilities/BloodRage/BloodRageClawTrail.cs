using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Vampirizm.Visuals
{
    [DefaultExecutionOrder(1000)]
    internal sealed class BloodRageClawTrail : MonoBehaviour
    {
        private const int Capacity = 48;
        private const float Lifetime = 0.16f;
        private readonly Vector3[,] _points = new Vector3[3, Capacity];
        private readonly Vector3[] _tips = new Vector3[3];
        private readonly float[] _times = new float[Capacity];
        private readonly LineRenderer[] _lines = new LineRenderer[3];
        private int _count, _clawCount;
        private bool _stopped;
        private float _width, _lastSample;

        internal static BloodRageClawTrail Create(bool heavy)
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return null;
            Material material = BloodRageActivationEffect.SmokeMaterial(Abilities.BloodSplashEffect.GetMaterial());
            if (material == null) return null;
            var root = new GameObject("BloodRageClawRibbons");
            var trail = root.AddComponent<BloodRageClawTrail>();
            trail._width = heavy ? 0.045f : 0.032f;
            trail._lastSample = Time.time;
            for (int i = 0; i < trail._lines.Length; i++)
            {
                var go = new GameObject("Claw" + i);
                go.transform.SetParent(root.transform, false);
                var line = go.AddComponent<LineRenderer>();
                line.sharedMaterial = material;
                line.useWorldSpace = false;
                line.positionCount = 0;
                line.numCapVertices = 2;
                line.numCornerVertices = 2;
                line.widthCurve = AnimationCurve.EaseInOut(0f, 0.05f, 1f, 1f);
                line.shadowCastingMode = ShadowCastingMode.Off;
                line.receiveShadows = false;
                line.generateLightingData = true;
                line.textureMode = LineTextureMode.Stretch;
                trail._lines[i] = line;
            }
            return trail;
        }

        internal void Sample(IReadOnlyList<Transform> claws)
        {
            if (_stopped || claws == null || claws.Count == 0) return;
            _lastSample = Time.time;
            int count = Mathf.Min(3, claws.Count);
            if (_clawCount != count) _count = 0;
            _clawCount = count;
            for (int claw = 0; claw < count; claw++)
            {
                if (claws[claw] == null) { Stop(); return; }
                _tips[claw] = claws[claw].TransformPoint(BloodRageVisual.ClawTip);
            }
            Trim();
            float distance = 0f;
            if (_count > 0)
                for (int claw = 0; claw < count; claw++)
                    distance = Mathf.Max(distance, (_tips[claw] - _points[claw, _count - 1]).sqrMagnitude);
            if (distance > 9f) _count = 0;
            if (_count > 0 && distance < 0.000025f) return;
            if (_count == Capacity) RemoveFirst();
            if (_count == 0) transform.position = _tips[0];
            for (int claw = 0; claw < count; claw++) _points[claw, _count] = _tips[claw];
            _times[_count++] = Time.time;
        }

        internal void Stop()
        {
            _stopped = true;
            Destroy(gameObject, Lifetime + 0.05f);
        }

        private void LateUpdate()
        {
            Trim();
            Draw();
            if (_count == 0 && (_stopped || Time.time - _lastSample > Lifetime)) Destroy(gameObject);
        }

        private void Trim()
        {
            while (_count > 0 && Time.time - _times[0] > Lifetime) RemoveFirst();
        }

        private void RemoveFirst()
        {
            --_count;
            for (int i = 0; i < _count; i++)
            {
                for (int claw = 0; claw < _clawCount; claw++) _points[claw, i] = _points[claw, i + 1];
                _times[i] = _times[i + 1];
            }
        }

        private void Draw()
        {
            float fade = _count > 0 ? Mathf.Clamp01(1f - (Time.time - _times[_count - 1]) / Lifetime) : 0f;
            for (int claw = 0; claw < _lines.Length; claw++)
            {
                LineRenderer line = _lines[claw];
                line.positionCount = _count > 1 && claw < _clawCount ? _count : 0;
                line.startColor = new Color(0.45f, 0.002f, 0.025f, 0f);
                line.endColor = new Color(1f, 0.08f, 0.16f, 0.9f * fade);
                line.widthMultiplier = _width * fade;
                if (_count < 2 || claw >= _clawCount) continue;
                for (int i = 0; i < _count; i++) line.SetPosition(i, _points[claw, i] - transform.position);
            }
        }
    }
}
