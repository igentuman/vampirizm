using UnityEngine;
using Vampirizm.Configuration;

namespace Vampirizm.Building
{
    internal sealed class BloodAltarRitualAnimation
    {
        private struct Pose
        {
            internal Vector3 Position, Scale;
            internal Quaternion Rotation;
            internal Pose(Transform bone)
            { Position = bone.localPosition; Rotation = bone.localRotation; Scale = bone.localScale; }
        }

        private readonly Animator _animator;
        private readonly AnimationClip _clip;
        private readonly Transform[] _bones;
        private readonly Pose[] _original, _applied;
        private bool _posed;

        internal BloodAltarRitualAnimation(Animator animator)
        {
            _animator = animator;
            if (animator == null || animator.runtimeAnimatorController == null) return;
            foreach (var source in animator.runtimeAnimatorController.animationClips)
            {
                if (source.name != "GuardianPower") continue;
                _clip = Object.Instantiate(source);
                _clip.name = "Blood altar GuardianPower";
                _clip.events = System.Array.Empty<AnimationEvent>();
                _bones = animator.GetComponentsInChildren<Transform>(true);
                _original = new Pose[_bones.Length];
                _applied = new Pose[_bones.Length];
                break;
            }
        }

        internal void Apply(float elapsed, AltarRitualConfig ritual)
        {
            Restore();
            if (_clip == null || _animator == null || elapsed < ritual.ChargeSeconds) return;
            float rise = Mathf.Clamp01((elapsed - ritual.ChargeSeconds) / ritual.LiftSeconds);
            float fall = Mathf.Clamp01((elapsed - ritual.StrikeAt) / ritual.SettleSeconds);
            const float hold = .35f;
            float progress = fall > 0f ? Mathf.Lerp(hold, 1f, fall) : hold * rise;
            float weight = Mathf.SmoothStep(0f, 1f, rise / .15f) * (1f - Mathf.SmoothStep(0f, 1f, fall));
            if (weight <= 0f) return;
            for (int i = 0; i < _bones.Length; i++)
                if (_bones[i] != null) _original[i] = new Pose(_bones[i]);

            Transform root = _animator.transform.root;
            var rootPose = new Pose(root);
            _clip.SampleAnimation(_animator.gameObject, progress * _clip.length);
            root.localPosition = rootPose.Position;
            root.localRotation = rootPose.Rotation;
            root.localScale = rootPose.Scale;
            for (int i = 0; i < _bones.Length; i++)
            {
                Transform bone = _bones[i];
                if (bone == null) continue;
                bone.localPosition = _original[i].Position;
                bone.localScale = _original[i].Scale;
                bone.localRotation = bone == _animator.transform ? _original[i].Rotation :
                    Quaternion.Slerp(_original[i].Rotation, bone.localRotation, weight);
                _applied[i] = new Pose(bone);
            }
            _posed = true;
        }

        internal void Restore()
        {
            if (!_posed) return;
            for (int i = 0; i < _bones.Length; i++)
            {
                Transform bone = _bones[i];
                if (bone != null && Quaternion.Angle(bone.localRotation, _applied[i].Rotation) < .01f)
                    bone.localRotation = _original[i].Rotation;
            }
            _posed = false;
        }

        internal void Destroy()
        {
            Restore();
            if (_clip != null) Object.Destroy(_clip);
        }
    }
}
