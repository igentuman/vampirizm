using System;
using System.Collections.Generic;
using UnityEngine;
using Vampirizm.Core;
using Vampirizm.Networking;

namespace Vampirizm.Visuals
{
    internal sealed class BloodRageProportions
    {
        private readonly Player _player;
        private readonly List<BoneScale> _bones = new List<BoneScale>();
        private readonly int[] _counts = new int[BloodEssenceProgression.Kinds.Length];

        private sealed class BoneScale
        {
            internal Transform Bone;
            internal BloodEssenceKind Kind;
            internal int LengthAxis;
            internal Vector3 Original, World, Applied;
            internal bool Scaled;
        }

        internal BloodRageProportions(Player player) => _player = player;

        internal void Bind(SkinnedMeshRenderer body)
        {
            var animator = _player.GetComponentInChildren<Animator>();
            var bones = body.bones;
            Bind(HumanBodyBones.Spine, "Spine1", BloodEssenceKind.Berserker, true);
            Bind(HumanBodyBones.LeftUpperArm, "LeftArm", BloodEssenceKind.Berserker, true);
            Bind(HumanBodyBones.RightUpperArm, "RightArm", BloodEssenceKind.Berserker, true);
            Bind(HumanBodyBones.Head, "Head", BloodEssenceKind.Serpent);
            Bind(HumanBodyBones.LeftHand, "LeftHand", BloodEssenceKind.Bear);
            Bind(HumanBodyBones.RightHand, "RightHand", BloodEssenceKind.Bear);
            Bind(HumanBodyBones.LeftUpperLeg, "LeftUpLeg", BloodEssenceKind.Ulv);
            Bind(HumanBodyBones.RightUpperLeg, "RightUpLeg", BloodEssenceKind.Ulv);

            void Bind(HumanBodyBones slot, string name, BloodEssenceKind kind, bool thickness = false)
            {
                var bone = animator != null && animator.isHuman ? animator.GetBoneTransform(slot) : null;
                if (bone == null) bone = Array.Find(bones, candidate => candidate != null && candidate.name == name);
                if (bone == null) return;
                int axis = thickness && bone.childCount > 0 ? DominantAxis(bone.GetChild(0).localPosition) : -1;
                _bones.Add(new BoneScale { Bone = bone, Kind = kind, LengthAxis = axis });
            }
        }

        internal void Apply()
        {
            if (_bones.Count == 0) return;
            bool changed = false, any = false;
            for (int i = 0; i <= (int)BloodEssenceKind.Berserker; ++i)
            {
                int count = VampireNetwork.EssenceCount(_player, (BloodEssenceKind)i);
                changed |= _counts[i] != count;
                _counts[i] = count;
                any |= count > 0;
            }
            if (changed)
            {
                RestoreScales();
                if (any) ApplyNewScales();
                return;
            }

            // Cloth and its colliders share the animated skeleton. Keep the local scales
            // stable across attack poses and only reapply a value if the animator reset it.
            foreach (var binding in _bones)
                if (binding.Scaled && binding.Bone != null && binding.Bone.localScale != binding.Applied)
                    binding.Bone.localScale = binding.Applied;
        }

        private void ApplyNewScales()
        {
            foreach (var binding in _bones)
            {
                if (binding.Bone == null) continue;
                binding.Original = binding.Bone.localScale;
                binding.World = AxisLengths(binding.Bone.localToWorldMatrix);
            }
            // Ancestors are bound first. Compensate for their scale so each bonus has its own size.
            foreach (var binding in _bones)
            {
                if (binding.Bone == null) continue;
                float factor = 1f + 0.02f * _counts[(int)binding.Kind];
                Vector3 world = AxisLengths(binding.Bone.localToWorldMatrix);
                Vector3 adjustment = new Vector3(Ratio(binding.World.x, world.x),
                    Ratio(binding.World.y, world.y), Ratio(binding.World.z, world.z));
                for (int axis = 0; axis < 3; ++axis)
                    if (axis != binding.LengthAxis) adjustment[axis] *= factor;
                binding.Applied = Vector3.Scale(binding.Original, adjustment);
                binding.Scaled = binding.Applied != binding.Original;
                if (binding.Scaled) binding.Bone.localScale = binding.Applied;
            }
        }

        private static int DominantAxis(Vector3 direction)
        {
            int axis = Mathf.Abs(direction.x) > Mathf.Abs(direction.y) ? 0 : 1;
            return Mathf.Abs(direction.z) > Mathf.Abs(direction[axis]) ? 2 : axis;
        }

        private static Vector3 AxisLengths(Matrix4x4 matrix)
            => new Vector3(matrix.GetColumn(0).magnitude, matrix.GetColumn(1).magnitude, matrix.GetColumn(2).magnitude);

        private static float Ratio(float original, float current) => current > 0.0001f ? original / current : 1f;

        internal void Restore()
        {
            RestoreScales();
            Array.Clear(_counts, 0, _counts.Length);
        }

        private void RestoreScales()
        {
            foreach (var binding in _bones)
            {
                if (binding.Scaled && binding.Bone != null && binding.Bone.localScale == binding.Applied)
                    binding.Bone.localScale = binding.Original;
                binding.Scaled = false;
            }
        }

        internal void Clear()
        {
            Restore();
            _bones.Clear();
        }
    }
}
