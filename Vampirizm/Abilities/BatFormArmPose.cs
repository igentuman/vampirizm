using UnityEngine;

namespace Vampirizm.Abilities
{
    internal sealed class BatFormArmPose
    {
        private struct ArmBone
        {
            internal Transform Bone;
            private Quaternion _original;
            private Quaternion _applied;
            private bool _posed;

            internal void Aim(Transform tip, Vector3 direction, float weight)
            {
                if (Bone == null || tip == null) return;
                _original = Bone.localRotation;
                Quaternion goal = Quaternion.FromToRotation(tip.position - Bone.position, direction) * Bone.rotation;
                Bone.rotation = Quaternion.Slerp(Bone.rotation, goal, weight);
                _applied = Bone.localRotation;
                _posed = true;
            }

            internal void Restore()
            {
                if (_posed && Bone != null && Quaternion.Angle(Bone.localRotation, _applied) < 0.01f)
                    Bone.localRotation = _original;
                _posed = false;
            }
        }

        private readonly Player _player;
        private ArmBone _leftUpper, _leftLower, _rightUpper, _rightLower;
        private Transform _leftHand, _rightHand;
        private SkinnedMeshRenderer _body;

        internal BatFormArmPose(Player player) => _player = player;

        internal void Apply(float progress)
        {
            SkinnedMeshRenderer body = _player.GetComponent<VisEquipment>()?.m_bodyModel;
            if (body == null) return;
            if (_body != body) Bind(body);

            // Guide the arms forward first, then snap them out and slightly upward.
            float open = Mathf.SmoothStep(0f, 1f, (progress - 0.2f) / 0.8f);
            float weight = Mathf.SmoothStep(0f, 1f, progress / 0.32f);
            PoseArm(ref _leftUpper, ref _leftLower, _leftHand, -1f, open, weight);
            PoseArm(ref _rightUpper, ref _rightLower, _rightHand, 1f, open, weight);
        }

        private void PoseArm(ref ArmBone upper, ref ArmBone lower, Transform hand, float side, float open, float weight)
        {
            Transform frame = _player.transform;
            Vector3 upperDirection = Vector3.Slerp(new Vector3(side * 0.25f, -0.7f, 0.55f),
                new Vector3(side, 0.12f, -0.1f), open);
            Vector3 lowerDirection = Vector3.Slerp(new Vector3(side * -0.15f, -0.1f, 1f),
                new Vector3(side, 0.34f, 0.13f), open);
            upper.Aim(lower.Bone, frame.TransformDirection(upperDirection), weight);
            lower.Aim(hand, frame.TransformDirection(lowerDirection), weight);
        }

        private void Bind(SkinnedMeshRenderer body)
        {
            _body = body;
            _leftUpper.Bone = _leftLower.Bone = _rightUpper.Bone = _rightLower.Bone = _leftHand = _rightHand = null;
            foreach (Transform bone in body.bones)
            {
                if (bone == null) continue;
                switch (bone.name)
                {
                    case "LeftArm": _leftUpper.Bone = bone; break;
                    case "LeftForeArm": _leftLower.Bone = bone; break;
                    case "LeftHand": _leftHand = bone; break;
                    case "RightArm": _rightUpper.Bone = bone; break;
                    case "RightForeArm": _rightLower.Bone = bone; break;
                    case "RightHand": _rightHand = bone; break;
                }
            }
        }

        internal void Restore()
        {
            _leftLower.Restore();
            _rightLower.Restore();
            _leftUpper.Restore();
            _rightUpper.Restore();
        }
    }
}
