using System.Collections.Generic;
using UnityEngine;
using Vampirizm.Visuals;

namespace Vampirizm.Abilities
{
    // Primary swings sample the full Skoll and Hati clips at the shared primary attack speed; BloodRageVisual
    // replaces the knife grip with open claw fingers afterwards. Secondary retains its procedural rake.
    // Private, event-free clips never dispatch native attacks or move the character root.
    internal sealed class BloodRageAnimation
    {
        private struct Bone
        {
            internal Transform Transform;
            internal Quaternion Original, Applied;
            internal Vector3 OriginalPosition, AppliedPosition;
            internal Vector3 OriginalScale;
            internal bool Leg;
        }
        // Wrist aiming is used only by the procedural secondary and missing-clip fallback.
        private const float WristWeight = 0.6f;
        private readonly Player _player;
        private readonly List<Bone> _applied = new List<Bone>(128);
        private readonly BloodRageHitStop _hitStop = new BloodRageHitStop();
        private Transform _root, _hips, _spine, _spine1, _chest, _neck, _head, _leftShoulder, _rightShoulder;
        private Transform _leftUpLeg, _leftLeg, _leftFoot, _rightUpLeg, _rightLeg, _rightFoot;
        private Transform _leftArm, _leftForearm, _leftHand, _rightArm, _rightForearm, _rightHand, _leftFinger, _rightFinger;
        private float _start, _duration;
        private int _phase;
        private Vector3 _direction;
        private Quaternion _attackFrame, _armFrame;
        private Vector3 _rightEntry, _leftEntry;
        private bool _hasHandEntry;
        private bool _active, _sounded, _dashEffects;
        private ParticleSystem _bodyTrail;
        private BloodRageClawTrail _rightClaws, _leftClaws;
        private Animator _animator;
        private Transform[] _bodyBones;
        private bool[] _legBones;
        private AnimationClip _source;
        private readonly Dictionary<AnimationClip, AnimationClip> _clips = new Dictionary<AnimationClip, AnimationClip>();

        // These are clip names in the shipped Player_animator, not its differently named triggers.
        // Never use Kickstep for a claw combo phase.
        internal static AnimationClip FindSource(Animator animator, int phase)
        {
            // Knife JumpAttack translates the skeleton ahead of the capsule, then pulls it back.
            // The lunge already moves the rigidbody; never layer a visual leap over it.
            if (phase == BloodRageCombatRules.Secondary || animator == null || animator.runtimeAnimatorController == null) return null;
            string expected = BloodRageCombatRules.PrimaryClipName(phase);
            foreach (AnimationClip clip in animator.runtimeAnimatorController.animationClips)
                if (clip.name == expected) return clip;
            return null;
        }
        internal bool Playing => _active && Time.time - _start < _duration;
        internal bool PrimaryPlaying => Playing && _phase != BloodRageCombatRules.Secondary;
        private float Progress => Playing ? Mathf.Clamp01((Time.time - _start) / _duration) : 1f;
        internal float WingStroke => Playing ? BloodRagePresentationRules.WingStroke(_phase, Progress) *
            (_phase >= 3 ? 1f : 0.55f) : 0f;
        internal float Accent => Playing ? BloodRagePresentationRules.Accent(_phase, Progress) : 0f;
        internal BloodRageAnimation(Player player) => _player = player;
        internal void Start(int phase, float duration, float start, Vector3 direction)
        {
            _phase = phase; _duration = duration; _start = start; _direction = direction; _active = true;
            _attackFrame = Quaternion.LookRotation(BloodRageMotion.Forward(direction, _player.transform.forward));
            _armFrame = _attackFrame;
            // Capture the visible pose before restoring last frame's offsets. A chained attack then
            // takes over from the hands' current positions instead of jumping to its wind-up goals.
            _hasHandEntry = false;
            if (phase != BloodRageCombatRules.Secondary) CaptureHandEntry();
            Restore();
            _sounded = false;
            _hitStop.Clear();
            StopTrails();
            _animator = _player.GetComponentInChildren<Animator>();
            AnimationClip original = FindSource(_animator, phase);
            _source = null;
            if (original != null)
            {
                if (!_clips.TryGetValue(original, out _source))
                {
                    _source = Object.Instantiate(original);
                    _source.name = "BloodRage " + original.name;
                    _source.events = System.Array.Empty<AnimationEvent>();
                    _clips.Add(original, _source);
                }
            }
        }
        internal void Apply()
        {
            Restore();
            if (!_active) return;
            // The pose holds on the contact frame; the clip resumes where it stopped.
            _start += _hitStop.Advance(Time.time);
            float t = (Time.time - _start) / _duration;
            if (t >= 1f || _player.IsDead() || _player.IsStaggering() || _player.InDodge()) { _active = false; StopTrails(); return; }
            bool secondary = _phase == BloodRageCombatRules.Secondary;
            if (!_sounded && t >= BloodRageCombatRules.HitWindowStart(_phase))
            {
                _sounded = true;
                // Each observer plays once, even when its body mesh is unavailable. Skip stale attacks.
                if (t <= BloodRageCombatRules.HitWindowEnd(_phase))
                {
                    Vector3 center = _player.GetCenterPoint();
                    if (secondary)
                    {
                        // Sword whoosh and a short camera kick on takeoff; attenuated by distance for observers.
                        // Knife/unarmed swing clips are nearly inaudible; two-handed clips carry a wind-up pre-roll.
                        EffectSpawner.SpawnLocalSound("sfx_sword_swing", center, 1f);
                        if (GameCamera.instance != null) GameCamera.instance.AddShake(center, 10f, 1.5f, false);
                    }
                    else
                    {
                        EffectSpawner.SpawnLocalSound("sfx_sword_swing", center, _phase == 3 ? 1f : 0.85f);
                        if (_phase == 3 && GameCamera.instance != null)
                            GameCamera.instance.AddShake(center, 7f, 0.65f, false);
                    }
                }
            }
            if (_dashEffects && t >= BloodRageCombatRules.HitWindowEnd(_phase)) StopTrails();
            if (!EnsureRig()) { StopTrails(); return; }
            if (secondary) ApplySecondary(t);
            else ApplyPrimary(Mathf.Clamp01(t));
        }

        private bool EnsureRig()
        {
            var equipment = _player.GetComponent<VisEquipment>();
            Transform root = equipment != null && equipment.m_bodyModel != null ? equipment.m_bodyModel.rootBone : null;
            if (root == null) return false;
            if (_root != root) { StopTrails(); Bind(root, equipment); _hasHandEntry = false; }
            return true;
        }

        private void Bind(Transform root, VisEquipment equipment)
        {
            _root = root;
            var bones = new List<Transform>(equipment.m_bodyModel.bones);
            // Some clips animate armature parents that are absent from the renderer's bone palette.
            for (Transform parent = root; parent != null && parent != _animator?.transform; parent = parent.parent)
            {
                if (parent == _player.transform) break;
                if (!bones.Contains(parent)) bones.Add(parent);
            }
            _bodyBones = bones.ToArray();
            _legBones = new bool[_bodyBones.Length];
            for (int i = 0; i < _bodyBones.Length; ++i)
            {
                string name = _bodyBones[i] != null ? _bodyBones[i].name : "";
                _legBones[i] = name.Contains("Leg") || name.Contains("Foot") || name.Contains("Toe");
            }
            _hips = Find("Hips"); _spine = Find("Spine"); _spine1 = Find("Spine1"); _chest = Find("Spine2");
            _neck = Find("Neck"); _head = Find("Head");
            _leftShoulder = Find("LeftShoulder"); _rightShoulder = Find("RightShoulder");
            _leftUpLeg = Find("LeftUpLeg"); _leftLeg = Find("LeftLeg"); _rightUpLeg = Find("RightUpLeg"); _rightLeg = Find("RightLeg");
            _leftFoot = Find("LeftFoot"); _rightFoot = Find("RightFoot");
            _leftArm = Find("LeftArm"); _leftForearm = Find("LeftForeArm"); _leftHand = Find("LeftHand");
            _rightArm = Find("RightArm"); _rightForearm = Find("RightForeArm"); _rightHand = Find("RightHand");
            _leftFinger = FingerBase(_leftHand); _rightFinger = FingerBase(_rightHand);
        }

        // A finger root (preferably the middle finger) gives a rig-independent "fingers point this way" axis.
        private static Transform FingerBase(Transform hand)
        {
            if (hand == null) return null;
            Transform first = null;
            foreach (Transform child in hand)
            {
                if (child.name.Contains("Middle")) return child;
                if (first == null) first = child;
            }
            return first;
        }

        private void ApplySecondary(float t)
        {
            // Coil the whole body, then drive both shoulders down through the rake. Physics alone
            // supplies the hop/lunge: the pelvis stays inside the capsule and grounded soles stay planted.
            float sweep = BloodRageMotion.SecondarySweepProgress(t);
            float recover = BloodRageCombatRules.HitWindowEnd(_phase);
            float weight = Mathf.SmoothStep(0f, 1f, t / 0.12f) * (1f - Mathf.SmoothStep(0f, 1f, (t - recover) / (1f - recover)));
            Vector3 leftPlant = _leftFoot != null ? _leftFoot.position : Vector3.zero;
            Vector3 rightPlant = _rightFoot != null ? _rightFoot.position : Vector3.zero;
            Quaternion leftSole = _leftFoot != null ? _leftFoot.rotation : Quaternion.identity;
            Quaternion rightSole = _rightFoot != null ? _rightFoot.rotation : Quaternion.identity;
            float drive = Mathf.Lerp(-1f, 1f, sweep);
            Shift(_hips, Vector3.down * (0.07f * weight));
            Offset(_hips, new Vector3(drive * 9f, 0f, 0f), weight);
            if (_player.IsOnGround())
            {
                Plant(_leftUpLeg, _leftLeg, _leftFoot, leftPlant, leftSole, -1f, weight);
                Plant(_rightUpLeg, _rightLeg, _rightFoot, rightPlant, rightSole, 1f, weight);
            }
            else
            {
                Offset(_leftUpLeg, new Vector3(Mathf.Lerp(-26f, 12f, sweep), 0f, -6f), weight);
                Offset(_rightUpLeg, new Vector3(Mathf.Lerp(-18f, 18f, sweep), 0f, 6f), weight);
                Offset(_leftLeg, new Vector3(Mathf.Lerp(48f, 20f, sweep), 0f, 0f), weight);
                Offset(_rightLeg, new Vector3(Mathf.Lerp(38f, 14f, sweep), 0f, 0f), weight);
            }
            Offset(_spine, new Vector3(drive * 7f, 0f, 0f), weight);
            Offset(_spine1, new Vector3(drive * 7f, 0f, 0f), weight);
            Offset(_chest, new Vector3(Mathf.Lerp(-16f, 25f, sweep), 0f, 0f), weight);
            Offset(_rightShoulder, new Vector3(0f, -drive * 10f, -8f), weight);
            Offset(_leftShoulder, new Vector3(0f, drive * 10f, 8f), weight);
            Offset(_head, new Vector3(-drive * 16f, 0f, 0f), weight);
            _armFrame = _attackFrame * Quaternion.Euler(drive * 23f, 0f, 0f);
            BloodRageMotion.Hands(_phase, Mathf.Clamp01(t), out Vector3 right, out Vector3 left);
            Arm(_rightArm, _rightForearm, _rightHand, right, 1f, weight);
            Arm(_leftArm, _leftForearm, _leftHand, left, -1f, weight);
            Vector3 claws = _attackFrame * new Vector3(0f, Mathf.Lerp(0.3f, -0.7f, sweep), 1f);
            Wrist(_rightHand, _rightFinger, claws, weight * WristWeight);
            Wrist(_leftHand, _leftFinger, claws, weight * WristWeight);
        }

        internal void UpdateTrails(IReadOnlyList<Transform> rightClaws, IReadOnlyList<Transform> leftClaws)
        {
            float t = Progress;
            if (!Playing || rightClaws == null || leftClaws == null ||
                t < BloodRageCombatRules.HitWindowStart(_phase) || t >= BloodRageCombatRules.HitWindowEnd(_phase) ||
                SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
            {
                if (_dashEffects) StopTrails();
                return;
            }
            bool heavy = _phase >= 3;
            if (!_dashEffects)
            {
                _dashEffects = true;
                if (_phase == BloodRageCombatRules.Secondary)
                {
                    _bodyTrail = DashTrailEffect.Play(_player.transform, Vector3.up * 0.9f, 1.4f, 10f,
                        new Color(0.55f, 0.015f, 0.045f, 0.25f), false, false);
                    if (_bodyTrail != null)
                    {
                        var renderer = _bodyTrail.GetComponent<ParticleSystemRenderer>();
                        renderer.sharedMaterial = BloodRageActivationEffect.SmokeMaterial(BloodSplashEffect.GetMaterial());
                        renderer.minParticleSize = 0f;
                        renderer.maxParticleSize = 0.04f;
                    }
                }
            }
            if ((_source != null || _phase != 1) && rightClaws.Count > 0)
            {
                if (_rightClaws == null) _rightClaws = BloodRageClawTrail.Create(heavy);
                _rightClaws?.Sample(rightClaws);
            }
            if ((_source != null || _phase == 1 || heavy) && leftClaws.Count > 0)
            {
                if (_leftClaws == null) _leftClaws = BloodRageClawTrail.Create(heavy);
                _leftClaws?.Sample(leftClaws);
            }
        }

        private void ApplyPrimary(float t)
        {
            if (_source != null)
            {
                // Preserve the native body/arm/wrist movement. Only blend the entry and recovery;
                // fingers are opened by BloodRageVisual after this sample, before drawing claw trails.
                SamplePrimary(t, PrimaryWeight(t));
                return;
            }
            // Custom rigs without the native clips retain the previous procedural claw swing.
            if (!_hasHandEntry) CaptureHandEntry();
            // The authored pose carries its own anticipation/recovery; this envelope only blends the layers
            // into locomotion at the very start and after the swing is spent.
            float weight = BloodRageStrikeRules.PoseWeight(t);
            bool grounded = _player.IsOnGround();
            Vector3 leftPlant = _leftFoot != null ? _leftFoot.position : Vector3.zero;
            Vector3 rightPlant = _rightFoot != null ? _rightFoot.position : Vector3.zero;
            Quaternion leftSole = _leftFoot != null ? _leftFoot.rotation : Quaternion.identity;
            Quaternion rightSole = _rightFoot != null ? _rightFoot.rotation : Quaternion.identity;
            StrikePose pose = BloodRageStrikeRules.Pose(_phase, t);
            _armFrame = _attackFrame * BloodRageMotion.BodyRotation(pose, weight);
            Shift(_hips, new Vector3(pose.HipsSide, pose.HipsDrop, 0f) * weight);
            Offset(_hips, new Vector3(pose.HipsPitch, pose.HipsYaw, pose.HipsRoll), weight);
            if (grounded)
            {
                // Thighs undo the pelvis twist/tilt so the feet keep pointing at the target.
                Offset(_leftUpLeg, new Vector3(pose.ThighCounterPitch, pose.ThighCounterYaw, 0f), weight);
                Offset(_rightUpLeg, new Vector3(pose.ThighCounterPitch, pose.ThighCounterYaw, 0f), weight);
                Transform leadThigh = pose.Lead < 0 ? _leftUpLeg : _rightUpLeg, leadKnee = pose.Lead < 0 ? _leftLeg : _rightLeg;
                Transform rearThigh = pose.Lead < 0 ? _rightUpLeg : _leftUpLeg, rearKnee = pose.Lead < 0 ? _rightLeg : _leftLeg;
                Offset(leadThigh, new Vector3(pose.LeadThighPitch, 0f, 0f), weight);
                Offset(leadKnee, new Vector3(pose.LeadKneeBend, 0f, 0f), weight);
                Offset(rearThigh, new Vector3(pose.RearThighPitch, 0f, 0f), weight);
                Offset(rearKnee, new Vector3(pose.RearKneeBend, 0f, 0f), weight);
                // The pelvis can now shift and dip without dragging either sole through the floor.
                Plant(_leftUpLeg, _leftLeg, _leftFoot, leftPlant, leftSole, -1f, weight);
                Plant(_rightUpLeg, _rightLeg, _rightFoot, rightPlant, rightSole, 1f, weight);
            }
            Offset(_spine, new Vector3(pose.SpinePitch, pose.SpineYaw, 0f), weight);
            Offset(_spine1, new Vector3(pose.Spine1Pitch, pose.Spine1Yaw, 0f), weight);
            Offset(_chest, new Vector3(pose.ChestPitch, pose.ChestYaw, 0f), weight);
            Offset(_rightShoulder, new Vector3(0f, pose.RightShoulderYaw, pose.RightShoulderRoll), weight);
            Offset(_leftShoulder, new Vector3(0f, pose.LeftShoulderYaw, pose.LeftShoulderRoll), weight);
            Offset(_neck, new Vector3(0f, pose.NeckYaw, 0f), weight);
            Offset(_head, new Vector3(pose.HeadPitch, pose.HeadYaw, 0f), weight);
            // The striking hand sweeps while its partner retracts into the next phase's chamber.
            // Blend the role exchange during anticipation only; hit-window goals remain the shared
            // combat curves, and the same clock also pauses both hands during hit-stop.
            BloodRageMotion.Hands(_phase, t, out Vector3 right, out Vector3 left);
            if (_hasHandEntry && t < BloodRageCombatRules.HitStart)
            {
                float exchange = Mathf.SmoothStep(0f, 1f, t / BloodRageCombatRules.HitStart);
                right = Vector3.Lerp(_rightEntry, right, exchange);
                left = Vector3.Lerp(_leftEntry, left, exchange);
            }
            bool rightHand = _phase != 1, leftHand = _phase == 1 || _phase >= 3;
            Arm(_rightArm, _rightForearm, _rightHand, right, 1f, weight);
            Arm(_leftArm, _leftForearm, _leftHand, left, -1f, weight);
            BloodRageStrikeRules.ClawDirection(_phase, out float up, out float forward);
            Vector3 claws = _attackFrame * new Vector3(0f, up, forward);
            Vector3 readyClaws = _armFrame * new Vector3(0f, 0.25f, 1f);
            Wrist(_rightHand, _rightFinger, rightHand ? claws : readyClaws, weight * (rightHand ? WristWeight : 0.35f));
            Wrist(_leftHand, _leftFinger, leftHand ? claws : readyClaws, weight * (leftHand ? WristWeight : 0.35f));
        }

        private void CaptureHandEntry()
        {
            if (_rightHand == null || _leftHand == null) return;
            Quaternion inverse = Quaternion.Inverse(_attackFrame);
            Vector3 center = _player.GetCenterPoint();
            // Inverse of BloodRageMotion.WorldPoint: metre-scale offsets follow player translation
            // during a step, but do not inherit the skeleton's scale or the previous attack heading.
            _rightEntry = inverse * (_rightHand.position - center) + Vector3.up * 1.1f;
            _leftEntry = inverse * (_leftHand.position - center) + Vector3.up * 1.1f;
            _hasHandEntry = true;
        }

        private float PrimaryWeight(float t)
        {
            float end = BloodRageCombatRules.HitWindowEnd(_phase);
            return Mathf.SmoothStep(0f, 1f, t / 0.06f) *
                (1f - Mathf.SmoothStep(0f, 1f, (t - end) / (1f - end)));
        }

        // Owner damage samples the same native hands, including skipped render frames and headless
        // execution. Temporary samples restore the visible pose immediately and dispatch no events.
        internal bool TryPrimaryHands(float progress, out Vector3 right, out Vector3 left)
        {
            right = left = Vector3.zero;
            if (_phase == BloodRageCombatRules.Secondary || _source == null || !EnsureRig() ||
                _rightHand == null || _leftHand == null) return false;
            int first = _applied.Count;
            try
            {
                SamplePrimary(progress, PrimaryWeight(progress));
                Quaternion inverse = Quaternion.Inverse(_attackFrame);
                Vector3 center = _player.GetCenterPoint();
                right = inverse * (_rightHand.position - center) + Vector3.up * 1.1f;
                left = inverse * (_leftHand.position - center) + Vector3.up * 1.1f;
                return true;
            }
            finally { Restore(first); }
        }

        // Full-body rotations, with armature translations/scales pinned so the existing physics step
        // remains the sole source of travel. Airborne primaries keep the underlying jump/fall legs.
        private void SamplePrimary(float progress, float weight)
        {
            if (_source == null || _animator == null || _bodyBones == null || weight <= 0f) return;
            bool grounded = _player.IsOnGround();
            int first = _applied.Count;
            for (int i = 0; i < _bodyBones.Length; ++i)
            {
                Transform bone = _bodyBones[i];
                if (bone != null) _applied.Add(new Bone { Transform = bone, Original = bone.localRotation, Leg = _legBones[i],
                    OriginalPosition = bone.localPosition, OriginalScale = bone.localScale });
            }
            Vector3 playerPosition = _player.transform.position, animatorPosition = _animator.transform.localPosition;
            Vector3 playerScale = _player.transform.localScale, animatorScale = _animator.transform.localScale;
            Quaternion playerRotation = _player.transform.rotation, animatorRotation = _animator.transform.localRotation;
            _source.SampleAnimation(_animator.gameObject, progress * _source.length);
            _player.transform.SetPositionAndRotation(playerPosition, playerRotation);
            _player.transform.localScale = playerScale;
            _animator.transform.localPosition = animatorPosition;
            _animator.transform.localRotation = animatorRotation;
            _animator.transform.localScale = animatorScale;
            for (int i = first; i < _applied.Count; ++i)
            {
                Bone bone = _applied[i];
                float blend = !grounded && bone.Leg ? 0f : weight;
                bone.Transform.localRotation = Quaternion.Slerp(bone.Original, bone.Transform.localRotation, blend);
                bone.Transform.localPosition = bone.OriginalPosition;
                bone.Transform.localScale = bone.OriginalScale;
                bone.Applied = bone.Transform.localRotation;
                bone.AppliedPosition = bone.Transform.localPosition;
                _applied[i] = bone;
            }
        }
        private Transform Find(string name)
        {
            foreach (Transform bone in _root.GetComponentsInChildren<Transform>(true)) if (bone.name == name) return bone;
            return null;
        }
        private void Save(Transform bone, Quaternion rotation)
        {
            var saved = new Bone { Transform = bone, Original = bone.localRotation, OriginalPosition = bone.localPosition };
            bone.rotation = rotation;
            saved.Applied = bone.localRotation;
            saved.AppliedPosition = bone.localPosition;
            _applied.Add(saved);
        }
        private void Offset(Transform bone, Vector3 angles, float weight)
        {
            if (bone == null || (angles.sqrMagnitude < 0.0001f)) return;
            Quaternion frame = _attackFrame;
            Quaternion delta = Quaternion.Slerp(Quaternion.identity, Quaternion.Euler(angles), weight);
            Save(bone, frame * delta * Quaternion.Inverse(frame) * bone.rotation);
        }
        private void Shift(Transform bone, Vector3 offset)
        {
            if (bone == null || offset.sqrMagnitude < 0.000001f) return;
            var saved = new Bone { Transform = bone, Original = bone.localRotation, Applied = bone.localRotation,
                OriginalPosition = bone.localPosition };
            bone.position += _attackFrame * offset;
            saved.AppliedPosition = bone.localPosition;
            _applied.Add(saved);
        }
        private void Plant(Transform upper, Transform lower, Transform foot, Vector3 position, Quaternion rotation, float side, float weight)
        {
            if (upper == null || lower == null || foot == null || weight <= 0f) return;
            Limb(upper, lower, foot, position, _attackFrame * new Vector3(side * 0.08f, 0f, 1f), weight);
            Save(foot, Quaternion.Slerp(foot.rotation, rotation, weight));
        }
        private void Arm(Transform upper, Transform lower, Transform hand, Vector3 localGoal, float side, float weight)
        {
            if (upper == null || lower == null || hand == null) return;
            Vector3 goal = BloodRageMotion.WorldPoint(_player, localGoal, _direction);
            // Elbows turn with the shoulder line, rather than being pulled toward the orbiting camera.
            Vector3 pole = _armFrame * new Vector3(side, 0f, -0.3f);
            Limb(upper, lower, hand, goal, pole, weight);
        }
        private void Limb(Transform upper, Transform lower, Transform hand, Vector3 goal, Vector3 bend, float weight)
        {
            Vector3 to = goal - upper.position;
            float a = Vector3.Distance(upper.position, lower.position), b = Vector3.Distance(lower.position, hand.position);
            if (a < 0.01f || b < 0.01f || to.sqrMagnitude < 0.0001f) return;
            float d = Mathf.Clamp(to.magnitude, Mathf.Abs(a - b) + 0.01f, a + b - 0.01f);
            Vector3 direction = to.normalized;
            Vector3 pole = Vector3.ProjectOnPlane(bend, direction);
            if (pole.sqrMagnitude < 0.0001f) pole = Vector3.ProjectOnPlane(lower.position - upper.position, direction);
            if (pole.sqrMagnitude < 0.0001f) pole = Vector3.Cross(direction, _attackFrame * Vector3.up);
            pole.Normalize();
            // Clamp the actual goal as well as the elbow triangle; never force a hyperextended joint.
            goal = upper.position + direction * d;
            float along = (a * a - b * b + d * d) / (2f * d);
            Vector3 elbow = upper.position + direction * along + pole * Mathf.Sqrt(Mathf.Max(0f, a * a - along * along));
            Quaternion rotation = Quaternion.FromToRotation(lower.position - upper.position, elbow - upper.position) * upper.rotation;
            Save(upper, Quaternion.Slerp(upper.rotation, rotation, weight));
            rotation = Quaternion.FromToRotation(hand.position - lower.position, goal - lower.position) * lower.rotation;
            Save(lower, Quaternion.Slerp(lower.rotation, rotation, weight));
        }
        // Turn the wrist so the fingers (and claws) point at the target instead of trailing the forearm.
        private void Wrist(Transform hand, Transform finger, Vector3 clawDirection, float weight)
        {
            if (hand == null || finger == null || weight <= 0f) return;
            Vector3 fingers = finger.position - hand.position;
            if (fingers.sqrMagnitude < 0.000001f || clawDirection.sqrMagnitude < 0.000001f) return;
            Quaternion rotation = Quaternion.FromToRotation(fingers, clawDirection) * hand.rotation;
            Save(hand, Quaternion.Slerp(hand.rotation, rotation, weight));
        }
        internal void Restore() => Restore(0);
        private void Restore(int first)
        {
            for (int i = _applied.Count - 1; i >= first; --i)
            {
                Bone bone = _applied[i];
                if (bone.Transform != null)
                {
                    if (Quaternion.Angle(bone.Transform.localRotation, bone.Applied) < 0.01f)
                        bone.Transform.localRotation = bone.Original;
                    if ((bone.Transform.localPosition - bone.AppliedPosition).sqrMagnitude < 0.000001f)
                        bone.Transform.localPosition = bone.OriginalPosition;
                }
            }
            _applied.RemoveRange(first, _applied.Count - first);
        }
        private void StopTrails()
        {
            _dashEffects = false;
            if (_rightClaws != null) _rightClaws.Stop();
            if (_leftClaws != null) _leftClaws.Stop();
            _rightClaws = _leftClaws = null;
            DashTrailEffect.Stop(_bodyTrail);
            _bodyTrail = null;
        }
        internal void FreezeFrame(float duration)
        {
            if (_active) _hitStop.Begin(Time.time, duration);
        }
        internal void Clear()
        {
            Restore(); _active = false; _source = null;
            _hasHandEntry = false;
            _hitStop.Clear();
            StopTrails();
            foreach (AnimationClip clip in _clips.Values) if (clip != null) Object.Destroy(clip);
            _clips.Clear();
        }
    }
}
