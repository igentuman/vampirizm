using UnityEngine;

namespace Vampirizm.Building
{
    internal sealed class TrophyStandVisual : MonoBehaviour
    {
        private const float BobAmplitude = .03f;
        private const float BobPeriod = 5f;
        // Rotation of attach_other on Valheim's vertical itemstand prefab.
        private static readonly Quaternion WallMountRotation = Quaternion.Euler(-90f, 180f, 0f);
        private static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");

        [SerializeField] private MeshRenderer _pedestal;
        [SerializeField] private Light _light;
        [SerializeField] private ParticleSystem _glow;
        private MaterialPropertyBlock _properties;
        private Transform _trophy;
        private Vector3 _restPosition;
        private float _mountedAt;
        private bool _occupied;

        internal void SetPresentation(MeshRenderer pedestal, Light light, ParticleSystem glow)
        {
            _pedestal = pedestal;
            _light = light;
            _glow = glow;
        }

        internal void SetTrophy(GameObject model, Transform anchor, ItemDrop.ItemData item)
        {
            if (_pedestal == null) return;
            _trophy = model != null ? model.transform : null;
            SetOccupied(_trophy != null);
            if (_trophy == null) return;

            var wallPose = item?.m_shared.m_itemStandOffsets.Find(
                offset => (offset.m_orientations & ItemStand.Orientation.Vertical) != 0);
            Quaternion wallOffset = wallPose != null ? Quaternion.Euler(wallPose.m_rotation) : Quaternion.identity;
            _trophy.localRotation = WallMountRotation * _trophy.localRotation * wallOffset;
            _restPosition = Vector3.zero;
            if (TryGetBounds(model, anchor, out Bounds bounds))
            {
                const float target = .75f;
                float size = Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z);
                float fitted = Mathf.Clamp(target * Mathf.Pow(size / target, .35f), .55f, 1f);
                float scale = fitted / size;
                Vector3 pivot = _trophy.localPosition;
                Vector3 center = pivot + (bounds.center - pivot) * scale;
                float bottom = pivot.y + (bounds.min.y - pivot.y) * scale;
                _trophy.localScale *= scale;
                _restPosition = pivot + new Vector3(-center.x, -bottom, -center.z);
            }
            _trophy.localPosition = _restPosition;
            _mountedAt = Time.time;
        }

        private void LateUpdate()
        {
            if (!_occupied) return;
            if (_trophy == null)
            {
                SetOccupied(false);
                return;
            }
            float phase = (Time.time - _mountedAt) * (2f * Mathf.PI / BobPeriod);
            _trophy.localPosition = _restPosition + Vector3.up * (BobAmplitude * Mathf.Sin(phase));
        }

        private void SetOccupied(bool occupied)
        {
            if (_occupied == occupied) return;
            _occupied = occupied;
            if (_light != null) _light.enabled = occupied;
            if (_glow != null)
            {
                if (occupied) _glow.Play(false);
                else _glow.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
            if (_pedestal == null) return;

            if (_properties == null) _properties = new MaterialPropertyBlock();
            _pedestal.GetPropertyBlock(_properties, TrophyStandModel.InlaySlot);
            _properties.SetColor(EmissionColor, TrophyStandModel.GlowColor * (occupied ? 1.65f : TrophyStandModel.IdleGlow));
            _pedestal.SetPropertyBlock(_properties, TrophyStandModel.InlaySlot);
        }

        private static bool TryGetBounds(GameObject model, Transform anchor, out Bounds combined)
        {
            combined = default;
            bool found = false;
            Matrix4x4 toAnchor = anchor.worldToLocalMatrix;
            foreach (Renderer renderer in model.GetComponentsInChildren<Renderer>())
            {
                if (!renderer.enabled) continue;
                Bounds bounds;
                if (renderer is SkinnedMeshRenderer skinned && skinned.sharedMesh != null)
                    bounds = skinned.localBounds;
                else if (renderer is MeshRenderer && renderer.TryGetComponent(out MeshFilter filter) && filter.sharedMesh != null)
                    bounds = filter.sharedMesh.bounds;
                else
                    continue;

                Matrix4x4 toLocal = toAnchor * renderer.localToWorldMatrix;
                Bounds converted = new Bounds(toLocal.MultiplyPoint3x4(bounds.center), Vector3.zero);
                for (int corner = 0; corner < 8; corner++)
                {
                    Vector3 point = new Vector3(
                        (corner & 1) == 0 ? bounds.min.x : bounds.max.x,
                        (corner & 2) == 0 ? bounds.min.y : bounds.max.y,
                        (corner & 4) == 0 ? bounds.min.z : bounds.max.z);
                    converted.Encapsulate(toLocal.MultiplyPoint3x4(point));
                }
                if (!IsFinite(converted.min) || !IsFinite(converted.max)) continue;
                if (found) combined.Encapsulate(converted);
                else combined = converted;
                found = true;
            }
            return found && IsFinite(combined.size) &&
                Mathf.Max(combined.size.x, combined.size.y, combined.size.z) > .0001f;
        }

        private static bool IsFinite(Vector3 point) =>
            !float.IsNaN(point.x) && !float.IsNaN(point.y) && !float.IsNaN(point.z) &&
            !float.IsInfinity(point.x) && !float.IsInfinity(point.y) && !float.IsInfinity(point.z);
    }
}
