using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Jotunn.Managers;
using SoftReferenceableAssets;
using UnityEngine;
using UnityEngine.Rendering;
using Vampirizm.Abilities;
using Vampirizm.Networking;
using Object = UnityEngine.Object;

namespace Vampirizm.Visuals
{
    internal sealed class BloodRageVisual
    {
        private readonly Player _player;
        private readonly BloodRageProportions _proportions;
        private readonly List<GameObject> _objects = new List<GameObject>();
        private readonly List<Mesh> _meshes = new List<Mesh>();
        private readonly List<Attachment> _attachments = new List<Attachment>();
        private readonly List<FingerPose> _fingerPoses = new List<FingerPose>();
        private readonly List<ActivationPose> _activationPoses = new List<ActivationPose>();
        private Transform[] _rightTrailClaws, _leftTrailClaws;
        internal static readonly Vector3 ClawTip = new Vector3(0f, -0.045f, 0.15f);
        private bool _wasActive;
        private float _activationTime = ActivationDuration;
        private const float ActivationDuration = BloodRagePresentationRules.ActivationDuration;
        private ParticleSystem _aura;
        private Light _rageLight;
        private readonly Dictionary<SkinnedMeshRenderer, SkinnedMeshRenderer> _glints = new Dictionary<SkinnedMeshRenderer, SkinnedMeshRenderer>();
        private SkinnedMeshRenderer _body;
        private Mesh _bodyMesh;
        private Material _ivory, _wing, _glint;
        private Texture2D _glintTexture;
        private SoftReference<Material> _glintTemplate;
        private bool _holdsTemplate;
        private bool _failed;
        private float _refreshAt;
        private Mesh _wingMesh;
        private Vector3[] _wingRest, _wingVertices, _wingRestNormals, _wingNormals;
        private float _wingReach, _wingPhase, _wingSpeed, _wingTurn, _wingLift;
        private Vector3 _lastPosition, _lastForward;
        private bool _hasWingMotion;
        private bool _wingJumpPending;
        private float _wingJumpTime = 1f;
        private const float WingJumpDuration = 0.65f;
        private static readonly Vector3 WingRoot = new Vector3(0.10f, -0.04f, -0.08f);
        private static readonly FieldInfo RightItem = AccessTools.Field(typeof(Humanoid), "m_rightItem");
        private static readonly FieldInfo LeftItem = AccessTools.Field(typeof(Humanoid), "m_leftItem");
        private static readonly FieldInfo[] ArmorFields = {
            AccessTools.Field(typeof(VisEquipment), "m_chestItemInstances"),
            AccessTools.Field(typeof(VisEquipment), "m_legItemInstances"),
            AccessTools.Field(typeof(VisEquipment), "m_helmetItemInstance")
        };

        private sealed class Attachment
        {
            internal Transform Root, Bone, Hand;
            internal bool Finger;
            internal Vector3 Tip, Up, HandUp;
            internal Quaternion BoneRotation;
        }

        private sealed class FingerPose
        {
            internal Transform Bone;
            internal Quaternion Curled, Original, Applied;
            internal bool HasApplied;
        }

        private sealed class ActivationPose
        {
            internal Transform Bone;
            internal Vector3 Angles;
            internal Quaternion Original, Applied;
            internal bool HasApplied;
        }

        internal BloodRageVisual(Player player)
        {
            _player = player;
            _proportions = new BloodRageProportions(player);
        }

        internal void Update(bool active, Action attackPose = null,
            Action<IReadOnlyList<Transform>, IReadOnlyList<Transform>> trailPose = null)
        {
            if (!active) { trailPose?.Invoke(null, null); Clear(); _failed = false; return; }
            if (_failed || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) { trailPose?.Invoke(null, null); return; }
            var equipment = _player.GetComponent<VisEquipment>();
            var body = equipment != null ? equipment.m_bodyModel : null;
            if (body == null || body.sharedMesh == null)
            {
                _proportions.Restore();
                trailPose?.Invoke(null, null);
                return;
            }
            try
            {
                if (_body != body || _bodyMesh != body.sharedMesh)
                {
                    Clear(false);
                    _body = body;
                    _bodyMesh = body.sharedMesh;
                    Build();
                }
                bool visible = body.enabled && !body.forceRenderingOff && body.gameObject.activeInHierarchy &&
                    !VampireNetwork.IsInvisible(_player) && !VampireNetwork.IsBatForm(_player);
                if (!_wasActive && visible)
                {
                    _wasActive = true;
                    _activationTime = 0f;
                    BloodRageActivationEffect.Play(_player);
                }
                UpdateActivationPose(visible);
                attackPose?.Invoke();
                if (visible) _proportions.Apply();
                else _proportions.Restore();
                UpdateFingerPose(visible);
                UpdateWings(visible);
                UpdateAura(visible);
                foreach (Attachment attachment in _attachments)
                {
                    if (attachment.Root == null || attachment.Bone == null) continue;
                    Vector3 scale = attachment.Bone.lossyScale;
                    attachment.Root.localScale = new Vector3(1f / Mathf.Max(Mathf.Abs(scale.x), 0.0001f),
                        1f / Mathf.Max(Mathf.Abs(scale.y), 0.0001f), 1f / Mathf.Max(Mathf.Abs(scale.z), 0.0001f));
                    if (attachment.Finger) UpdateClaw(attachment);
                    else attachment.Root.SetPositionAndRotation(attachment.Bone.position,
                        attachment.Bone.rotation * attachment.BoneRotation);
                    attachment.Root.gameObject.SetActive(visible);
                }
                trailPose?.Invoke(visible ? _rightTrailClaws : null, visible ? _leftTrailClaws : null);
                EnsureGlint();
                if (Time.unscaledTime >= _refreshAt)
                {
                    _refreshAt = Time.unscaledTime + 0.5f;
                    RefreshGlints(equipment);
                }
                foreach (var pair in _glints)
                {
                    if (pair.Value == null) continue;
                    bool shown = visible && pair.Key != null && pair.Key.enabled && !pair.Key.forceRenderingOff &&
                        pair.Key.gameObject.activeInHierarchy && pair.Key.sharedMesh != null &&
                        pair.Key.sharedMesh == pair.Value.sharedMesh;
                    pair.Value.gameObject.SetActive(shown);
                    if (!shown) continue;
                    pair.Value.localBounds = pair.Key.localBounds;
                    for (int i = 0; i < pair.Key.sharedMesh.blendShapeCount; i++)
                        pair.Value.SetBlendShapeWeight(i, pair.Key.GetBlendShapeWeight(i));
                }
                float pulse = BloodRagePresentationRules.ActivationWeight(_activationTime);
                if (_glint != null)
                {
                    float shimmer = 0.5f + 0.5f * Mathf.Sin(Time.time * 3f);
                    float accent = _player.GetComponent<Vampirizm.Core.VampireController>()?.BloodRage?.Combat.VisualAccent ?? 0f;
                    _glint.SetColor("_Color", new Color(0.75f + pulse * 0.9f + shimmer * 0.2f + accent * 0.8f,
                        0.012f + accent * 0.025f, 0.035f + accent * 0.045f, 1f));
                    _glint.SetTextureOffset("_MainTex", new Vector2(0f, Mathf.Repeat(-Time.time * 0.45f, 1f)));
                }
                _activationTime = Mathf.Min(_activationTime + Time.deltaTime, ActivationDuration);
            }
            catch (Exception exception)
            {
                trailPose?.Invoke(null, null);
                Clear();
                _failed = true;
                Plugin.Warn("Blood Rage visuals unavailable: " + exception.Message);
            }
        }

        private void Build()
        {
            _proportions.Bind(_body);
            if (_body.sharedMaterials.Length == 0) return;
            _ivory = SurfaceMaterial(_body.sharedMaterials[0], "BloodRageClaws", new Color(0.88f, 0.76f, 0.64f));
            _wing = SurfaceMaterial(_body.sharedMaterials[0], "BloodRageWings", new Color(0.16f, 0.012f, 0.025f));
            BindClaws();
            Transform spine = Array.Find(_body.bones, bone => bone != null && bone.name == "Spine2") ??
                Array.Find(_body.bones, bone => bone != null && bone.name == "Spine1") ?? _body.rootBone;
            AddActivationPose(spine, Vector3.zero);
            AddActivationPose(Array.Find(_body.bones, bone => bone != null && bone.name == "Head"), new Vector3(-22f, 0f, 0f));
            AddActivationPose(Array.Find(_body.bones, bone => bone != null && bone.name == "LeftArm"), new Vector3(-18f, -12f, -44f));
            AddActivationPose(Array.Find(_body.bones, bone => bone != null && bone.name == "RightArm"), new Vector3(-18f, 12f, 44f));
            if (!AttachBatWings(spine))
            {
                Plugin.Warn("Blood Rage: bat wing mesh unavailable; using procedural wings.");
                AttachWings(spine, WingsMesh());
            }
            BuildAura();
        }

        private void BindClaws()
        {
            var fingers = new HashSet<Transform>();
            Animator animator = _player.GetComponentInChildren<Animator>();
            if (animator != null && animator.isHuman)
            {
                foreach (HumanBodyBones bone in new[] { HumanBodyBones.LeftThumbDistal, HumanBodyBones.LeftIndexDistal,
                    HumanBodyBones.LeftMiddleDistal, HumanBodyBones.LeftRingDistal, HumanBodyBones.LeftLittleDistal,
                    HumanBodyBones.RightThumbDistal, HumanBodyBones.RightIndexDistal, HumanBodyBones.RightMiddleDistal,
                    HumanBodyBones.RightRingDistal, HumanBodyBones.RightLittleDistal })
                {
                    Transform finger = animator.GetBoneTransform(bone);
                    if (finger != null) fingers.Add(finger);
                }
            }
            if (fingers.Count == 0)
            {
                foreach (Transform bone in _body.rootBone.GetComponentsInChildren<Transform>(true))
                {
                    string name = bone.name.ToLowerInvariant().Replace("_", "").Replace(".", "");
                    bool finger = name.Contains("thumb") || name.Contains("index") || name.Contains("middle") ||
                        name.Contains("ring") || name.Contains("pinky") || name.Contains("little") || name.Contains("finger");
                    if (finger && (name.EndsWith("3") || name.EndsWith("distal"))) fingers.Add(bone);
                }
            }
            Transform[] bones = _body.bones;
            Matrix4x4[] bindPoses = _bodyMesh.bindposes;
            var rest = new Dictionary<Transform, Matrix4x4>();
            for (int i = 0; i < Mathf.Min(bones.Length, bindPoses.Length); i++)
                if (bones[i] != null) rest[bones[i]] = bindPoses[i].inverse;
            Transform FindBone(HumanBodyBones slot, string name) =>
                (animator != null && animator.isHuman ? animator.GetBoneTransform(slot) : null) ??
                Array.Find(bones, bone => bone != null && bone.name == name);

            Transform left = FindBone(HumanBodyBones.LeftHand, "LeftHand");
            Transform right = FindBone(HumanBodyBones.RightHand, "RightHand");
            Vector3 leftUp = HandUp(rest, left, FindBone(HumanBodyBones.LeftIndexProximal, "LeftHandIndex1"),
                FindBone(HumanBodyBones.LeftLittleProximal, "LeftHandPinky1"), true);
            Vector3 rightUp = HandUp(rest, right, FindBone(HumanBodyBones.RightIndexProximal, "RightHandIndex1"),
                FindBone(HumanBodyBones.RightLittleProximal, "RightHandPinky1"), false);
            Mesh claw = ClawMesh();
            foreach (Transform finger in fingers)
            {
                Transform hand = left != null && finger.IsChildOf(left) ? left :
                    right != null && finger.IsChildOf(right) ? right : null;
                Vector3 up = hand == null ? Vector3.zero : hand == left ? leftUp : rightUp;
                Vector3 tip = ClawAnchor(finger, rest);
                AttachClaw(finger, claw, tip, hand, up);
                if ((_bodyMesh.name == "body" || _bodyMesh.name == "bodyfem") && up.sqrMagnitude > 0f)
                    AddFingerPose(finger, tip, hand, -rest[hand].MultiplyVector(up), rest);
            }
            if (fingers.Count == 0) Plugin.Warn("Blood Rage: no distal finger bones found; claws unavailable on this model.");
            _rightTrailClaws = TrailClaws(right);
            _leftTrailClaws = TrailClaws(left);
        }

        private static Vector3 HandUp(Dictionary<Transform, Matrix4x4> rest, Transform hand,
            Transform index, Transform little, bool left)
        {
            if (hand == null || index == null || little == null || !rest.TryGetValue(hand, out Matrix4x4 wrist) ||
                !rest.TryGetValue(index, out Matrix4x4 indexBase) || !rest.TryGetValue(little, out Matrix4x4 littleBase))
                return Vector3.zero;
            Vector3 across = ((Vector3)(littleBase.GetColumn(3) - indexBase.GetColumn(3))).normalized;
            Vector3 forward = ((Vector3)((indexBase.GetColumn(3) + littleBase.GetColumn(3)) * 0.5f - wrist.GetColumn(3))).normalized;
            // The plane through the wrist and outer knuckles gives a mirrored dorsal normal.
            Vector3 dorsal = left ? Vector3.Cross(across, forward) : Vector3.Cross(forward, across);
            return wrist.inverse.MultiplyVector(dorsal).normalized;
        }

        private static Vector3 ClawAnchor(Transform finger, Dictionary<Transform, Matrix4x4> rest)
        {
            foreach (Transform child in finger)
                if (child.name.EndsWith("_end", StringComparison.OrdinalIgnoreCase) && child.localPosition != Vector3.zero)
                    return child.localPosition;
            if (finger.parent == null) return finger.InverseTransformVector(finger.up * 0.03f);
            if (rest.TryGetValue(finger, out Matrix4x4 bone) && rest.TryGetValue(finger.parent, out Matrix4x4 parent))
                return -bone.inverse.MultiplyPoint3x4(parent.GetColumn(3));
            return -finger.InverseTransformPoint(finger.parent.position);
        }

        private void BuildAura()
        {
            Material material = BloodRageActivationEffect.SmokeMaterial(BloodSplashEffect.GetMaterial());
            if (material == null) return;
            var root = new GameObject("BloodRageEmbers");
            root.transform.SetParent(_player.transform, false);
            root.transform.localPosition = Vector3.up * 0.85f;
            _objects.Add(root);
            _aura = root.AddComponent<ParticleSystem>();
            _aura.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = _aura.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.15f, 0.45f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.055f);
            main.startColor = new Color(1.4f, 0.025f, 0.07f, 0.65f);
            main.maxParticles = 32;
            main.gravityModifier = -0.08f;
            var emission = _aura.emission;
            emission.rateOverTime = 14f;
            var shape = _aura.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.55f;
            var color = _aura.colorOverLifetime;
            color.enabled = true;
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(0f, 1f) });
            color.color = new ParticleSystem.MinMaxGradient(fade);
            var renderer = root.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.minParticleSize = 0f;
            renderer.maxParticleSize = 0.025f;
            _rageLight = root.AddComponent<Light>();
            _rageLight.type = LightType.Point;
            _rageLight.color = new Color(1f, 0.015f, 0.045f);
            _rageLight.range = 3f;
            _rageLight.shadows = LightShadows.None;
            _rageLight.intensity = 0f;
        }

        private void UpdateAura(bool visible)
        {
            if (_aura == null) return;
            _aura.gameObject.SetActive(visible);
            if (!visible)
            {
                _aura.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                return;
            }
            if (!_aura.isPlaying) _aura.Play();
            float accent = _player.GetComponent<Vampirizm.Core.VampireController>()?.BloodRage?.Combat.VisualAccent ?? 0f;
            float heartbeat = Mathf.Pow(0.5f + 0.5f * Mathf.Sin(Time.time * 5.5f), 3f);
            _rageLight.intensity = 0.25f + heartbeat * 0.18f + accent * 0.75f;
        }

        private void EnsureGlint()
        {
            if (_glint != null || _holdsTemplate || !AssetManager.Instance.IsReady()) return;
            _glintTemplate = AssetManager.Instance.GetSoftReference<Material>("BloodLightning_Splat");
            if (!_glintTemplate.IsValid) return;
            _holdsTemplate = true;
            if (_glintTemplate.Load() != LoadResult.Succeeded) return;
            _glint = new Material(_glintTemplate.Asset) { name = "BloodRageGlint" };
            _glint.shaderKeywords = Array.Empty<string>();
            const int size = 64;
            _glintTexture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "BloodRageGlintMask",
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear
            };
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float phase = Mathf.Repeat((x + y) / (float)size, 1f);
                float distance = Mathf.Min(phase, 1f - phase);
                float highlight = Mathf.Pow(Mathf.Clamp01(1f - distance / 0.18f), 3f);
                float brightness = 0.07f + highlight * 0.93f;
                pixels[y * size + x] = new Color(brightness, brightness, brightness, 1f);
            }
            _glintTexture.SetPixels(pixels);
            _glintTexture.Apply(false, true);
            _glint.SetTexture("_MainTex", _glintTexture);
            _glint.SetTextureScale("_MainTex", Vector2.one);
            _glint.SetFloat("_EmissionEnabled", 0f);
            _glint.SetFloat("_SoftParticlesEnabled", 0f);
            _glint.SetFloat("_CameraFadingEnabled", 0f);
            _glint.SetFloat("_DistortionEnabled", 0f);
            _glint.SetFloat("_ColorMode", 0f);
            _glint.SetFloat("_Mode", 4f);
            _glint.SetInt("_BlendOp", (int)BlendOp.Add);
            _glint.SetInt("_SrcBlend", (int)BlendMode.One);
            _glint.SetInt("_DstBlend", (int)BlendMode.One);
            _glint.SetInt("_ZWrite", 0);
            _glint.SetInt("_Cull", (int)CullMode.Back);
            _glint.EnableKeyword("_ALPHABLEND_ON");
            _glint.SetOverrideTag("RenderType", "Transparent");
            _glint.renderQueue = (int)RenderQueue.Transparent;
        }

        private static Material SurfaceMaterial(Material source, string name, Color color)
        {
            var material = new Material(source) { name = name };
            foreach (string property in material.GetTexturePropertyNames())
                material.SetTexture(property, property == "_MainTex" ? Texture2D.whiteTexture : null);
            foreach (string property in new[] { "_Color", "_SkinColor", "_SkinColor1", "_SkinColor2" })
                if (material.HasProperty(property)) material.SetColor(property, color);
            material.DisableKeyword("_NORMALMAP");
            return material;
        }

        private Transform AttachMesh(string name, Transform bone, Mesh mesh, Material material)
        {
            var go = new GameObject(name) { layer = _body.gameObject.layer };
            _objects.Add(go);
            go.transform.SetParent(bone, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
            return go.transform;
        }

        private void AttachClaw(Transform bone, Mesh mesh, Vector3 tip, Transform hand, Vector3 handUp)
        {
            Vector3 direction = tip != Vector3.zero ? tip.normalized : Vector3.up;
            Vector3 up = Vector3.ProjectOnPlane(Vector3.forward, direction);
            if (up.sqrMagnitude < 0.001f) up = Vector3.ProjectOnPlane(Vector3.right, direction);
            _attachments.Add(new Attachment
            {
                Root = AttachMesh("BloodRageClaw", bone, mesh, _ivory), Bone = bone, Hand = hand, Finger = true,
                Tip = tip, Up = up.normalized, HandUp = handUp
            });
        }

        private static void UpdateClaw(Attachment claw)
        {
            Vector3 tip = claw.Bone.TransformVector(claw.Tip);
            float length = tip.magnitude;
            Vector3 direction = length > 0.00001f ? tip / length : claw.Bone.up;
            Vector3 up = claw.Hand != null ? Vector3.ProjectOnPlane(claw.Hand.TransformDirection(claw.HandUp), direction) : Vector3.zero;
            if (up.sqrMagnitude < 0.001f) up = claw.Bone.TransformDirection(claw.Up);
            // The procedural mesh curves toward local -Y, so +Y points away from the palm.
            claw.Root.SetPositionAndRotation(claw.Bone.position + direction * Mathf.Max(0f, length - 0.008f),
                Quaternion.LookRotation(direction, up));
        }

        private void AttachWings(Transform spine, Mesh mesh)
        {
            _attachments.Add(new Attachment
            {
                Root = AttachMesh("BloodRageWings", spine, mesh, _wing), Bone = spine, BoneRotation = AttachmentRotation(spine)
            });
            _wingMesh = mesh;
            _wingRest = mesh.vertices;
            _wingRestNormals = mesh.normals;
            _wingVertices = new Vector3[_wingRest.Length];
            _wingNormals = new Vector3[_wingRestNormals.Length];
            _wingReach = Mathf.Max(mesh.bounds.extents.x - WingRoot.x, 0.01f);
            mesh.MarkDynamic();
        }

        private Transform[] TrailClaws(Transform hand)
        {
            var claws = new List<Attachment>();
            foreach (Attachment attachment in _attachments)
                if (attachment.Finger && hand != null && attachment.Hand == hand) claws.Add(attachment);
            claws.Sort((a, b) =>
            {
                int priority = TrailFingerPriority(a.Bone.name).CompareTo(TrailFingerPriority(b.Bone.name));
                return priority != 0 ? priority : string.CompareOrdinal(a.Bone.name, b.Bone.name);
            });
            var result = new Transform[Mathf.Min(3, claws.Count)];
            for (int i = 0; i < result.Length; i++) result[i] = claws[i].Root;
            return result;
        }

        private static int TrailFingerPriority(string name)
        {
            name = name.ToLowerInvariant();
            if (name.Contains("index")) return 0;
            if (name.Contains("middle")) return 1;
            if (name.Contains("ring")) return 2;
            return name.Contains("thumb") ? 4 : 3;
        }

        private Quaternion AttachmentRotation(Transform bone)
        {
            int index = Array.IndexOf(_body.bones, bone);
            Matrix4x4[] poses = _bodyMesh.bindposes;
            Quaternion rest = index >= 0 && index < poses.Length
                ? _body.transform.rotation * poses[index].inverse.rotation
                : bone.rotation;
            return Quaternion.Inverse(rest) * _player.transform.rotation;
        }

        internal void OnJump() => _wingJumpPending = true;

        private void UpdateWings(bool visible)
        {
            if (_wingMesh == null) return;
            Vector3 position = _player.transform.position, forward = _player.transform.forward;
            float dt = Time.deltaTime;
            bool airborne = !_player.IsOnGround() && !_player.IsSwimming() && !_player.IsAttached();
            if (!_hasWingMotion || !visible)
            {
                _lastPosition = position;
                _lastForward = forward;
                _hasWingMotion = true;
                _wingSpeed = _wingTurn = _wingLift = 0f;
                _wingJumpTime = 1f;
            }
            if (!visible) { _wingJumpPending = false; return; }
            if (dt <= 0f) return;
            if (_wingJumpPending)
            {
                _wingJumpTime = 0f;
                _wingJumpPending = false;
            }
            Vector3 displacement = position - _lastPosition;
            Vector3 velocity = displacement.sqrMagnitude < 4f ? displacement / dt : Vector3.zero;
            float blend = 1f - Mathf.Exp(-8f * dt);
            _wingSpeed = Mathf.Lerp(_wingSpeed, Mathf.Clamp01(new Vector2(velocity.x, velocity.z).magnitude / 6f), blend);
            _wingTurn = Mathf.Lerp(_wingTurn,
                Mathf.Clamp(Vector3.SignedAngle(_lastForward, forward, Vector3.up) / dt / 180f, -1f, 1f), blend);
            _wingLift = Mathf.Lerp(_wingLift, Mathf.Clamp(velocity.y / 5f, -1f, 1f), blend);
            _lastPosition = position;
            _lastForward = forward;
            _wingJumpTime = Mathf.Min(_wingJumpTime + dt, 1f);
            float jump = Mathf.Clamp01(_wingJumpTime / WingJumpDuration);
            float jumpSwing = jump < 0.2f ? Mathf.SmoothStep(0f, 32f, jump / 0.2f)
                : jump < 0.55f ? Mathf.SmoothStep(32f, -42f, (jump - 0.2f) / 0.35f)
                : Mathf.SmoothStep(-42f, 0f, (jump - 0.55f) / 0.45f);
            float jumpWeight = Mathf.Sin(jump * Mathf.PI);
            _wingPhase = Mathf.Repeat(_wingPhase + dt * (2.8f + _wingSpeed * 4.5f + (airborne ? 2f : 0f)), Mathf.PI * 2f);
            float flap = Mathf.Sin(_wingPhase) * (14f + _wingSpeed * 14f + (airborne ? 14f : 0f));
            float activation = Mathf.Clamp01(_activationTime / ActivationDuration);
            float unfold = BloodRagePresentationRules.Release(_activationTime);
            float activationFlap = Mathf.Sin(Mathf.Clamp01((activation - 0.26f) / 0.74f) * Mathf.PI * 2f) * 42f;
            float strike = _player.GetComponent<Vampirizm.Core.VampireController>()?.BloodRage?.Combat.VisualWingStroke ?? 0f;
            for (int i = 0; i < _wingRest.Length; i++)
            {
                Vector3 point = _wingRest[i];
                float side = point.x < 0f ? -1f : 1f;
                Vector3 root = new Vector3(side * WingRoot.x, WingRoot.y, WingRoot.z);
                float reach = Mathf.Clamp01((Mathf.Abs(point.x) - WingRoot.x) / _wingReach);
                float sweep = (1f - unfold) * 65f + 12f + reach * 20f + _wingSpeed * 18f + side * _wingTurn * 14f - jumpWeight * 16f - strike * 28f;
                float rise = 8f + activationFlap + (flap - _wingLift * 10f) * (1f - jumpWeight) * (1f - Mathf.Abs(strike) * 0.7f)
                    + jumpSwing + side * _wingTurn * 9f - strike * 30f;
                Quaternion bend = Quaternion.Euler(0f, side * sweep, side * rise);
                _wingVertices[i] = root + bend * (point - root);
                if (i < _wingRestNormals.Length) _wingNormals[i] = bend * _wingRestNormals[i];
            }
            _wingMesh.vertices = _wingVertices;
            if (_wingNormals.Length == _wingVertices.Length) _wingMesh.normals = _wingNormals;
            _wingMesh.RecalculateBounds();
        }

        private void AddActivationPose(Transform bone, Vector3 angles)
        {
            if (bone != null) _activationPoses.Add(new ActivationPose { Bone = bone, Angles = angles });
        }

        private void RestoreActivationPose()
        {
            for (int i = _activationPoses.Count - 1; i >= 0; i--)
            {
                ActivationPose pose = _activationPoses[i];
                if (pose.HasApplied && pose.Bone != null && Quaternion.Angle(pose.Bone.localRotation, pose.Applied) < 0.01f)
                    pose.Bone.localRotation = pose.Original;
                pose.HasApplied = false;
            }
        }

        private void UpdateActivationPose(bool visible)
        {
            RestoreActivationPose();
            if (!visible ||
                _player.GetComponent<Vampirizm.Core.VampireController>()?.BloodRage?.Combat.VisualBusy == true) return;
            if (_player.InAttack() || _player.IsBlocking() || _player.InDodge() || _player.IsStaggering() ||
                _player.InEmote() || _player.IsSwimming() || _player.IsAttached() || _player.IsDead() ||
                _player.InMinorAction() || _player.InPlaceMode() || _player.IsTeleporting() ||
                RightItem?.GetValue(_player) != null || LeftItem?.GetValue(_player) != null) return;
            bool transforming = _activationTime < ActivationDuration;
            float idle = _player.IsOnGround() ? Mathf.Lerp(0.22f, 0.08f, _wingSpeed) * (0.9f + 0.1f * Mathf.Sin(Time.time * 2.8f)) : 0f;
            float weight = transforming ? BloodRagePresentationRules.ActivationWeight(_activationTime) : idle;
            float release = BloodRagePresentationRules.Release(_activationTime);
            if (transforming) weight = Mathf.Max(weight, idle * Mathf.SmoothStep(0f, 1f, (_activationTime - 0.9f) / 0.35f));
            foreach (ActivationPose pose in _activationPoses)
            {
                if (pose.Bone == null) continue;
                pose.Original = pose.Bone.localRotation;
                Vector3 angles = pose.Angles;
                if (pose == _activationPoses[0]) angles.x = transforming
                    ? Mathf.Lerp(Mathf.Lerp(30f, -24f, release), 12f, Mathf.SmoothStep(0f, 1f, (_activationTime - 0.7f) / 0.4f)) : 12f;
                else if (transforming && pose.Bone.name == "Head") angles.x = Mathf.Lerp(10f, -26f, release);
                else if (transforming && (pose.Bone.name == "LeftArm" || pose.Bone.name == "RightArm"))
                {
                    float side = pose.Bone.name == "LeftArm" ? -1f : 1f;
                    angles = new Vector3(Mathf.Lerp(24f, -24f, release), side * 12f, side * Mathf.Lerp(12f, 46f, release));
                    angles = Vector3.Lerp(angles, pose.Angles, Mathf.SmoothStep(0f, 1f, (_activationTime - 0.7f) / 0.4f));
                }
                Quaternion offset = Quaternion.Slerp(Quaternion.identity, Quaternion.Euler(angles), weight);
                Quaternion frame = _player.transform.rotation;
                pose.Bone.rotation = frame * offset * Quaternion.Inverse(frame) * pose.Bone.rotation;
                pose.Applied = pose.Bone.localRotation;
                pose.HasApplied = true;
            }
        }

        private void AddFingerPose(Transform distal, Vector3 tip, Transform hand, Vector3 palm,
            Dictionary<Transform, Matrix4x4> rest)
        {
            int finger = TrailFingerPriority(distal.name);
            Transform next = null;
            for (Transform bone = distal; bone != hand && bone != null; next = bone, bone = bone.parent)
            {
                if (_fingerPoses.Exists(pose => pose.Bone == bone)) continue;
                if (bone.parent == null || !rest.TryGetValue(bone, out Matrix4x4 joint) ||
                    !rest.TryGetValue(bone.parent, out Matrix4x4 parent)) continue;
                Matrix4x4 inverse = joint.inverse;
                Vector3 forward = tip;
                if (next != null)
                {
                    if (!rest.TryGetValue(next, out Matrix4x4 child)) continue;
                    forward = inverse.MultiplyPoint3x4(child.GetColumn(3));
                }
                Vector3 axis = Vector3.Cross(forward.normalized, inverse.MultiplyVector(palm).normalized);
                if (axis.sqrMagnitude < 0.001f) continue;

                // Flex most at the middle joint and a little more on the ring and little fingers.
                float bend = next == null ? 8f : bone.parent == hand ? 10f : 16f;
                bend = finger == 4 ? bend * 0.6f : bend + finger * 1.5f;
                Quaternion neutral = (parent.inverse * joint).rotation;
                _fingerPoses.Add(new FingerPose { Bone = bone, Curled = neutral * Quaternion.AngleAxis(bend, axis.normalized) });
            }
        }

        internal void RestoreFingerPose()
        {
            foreach (FingerPose pose in _fingerPoses)
            {
                if (pose.HasApplied && pose.Bone != null && Quaternion.Angle(pose.Bone.localRotation, pose.Applied) < 0.01f)
                    pose.Bone.localRotation = pose.Original;
                pose.HasApplied = false;
            }
        }

        private void UpdateFingerPose(bool visible)
        {
            bool clawAttack = _player.GetComponent<Vampirizm.Core.VampireController>()?.BloodRage?.Combat.VisualBusy == true;
            if (!visible || (_player.InAttack() && !clawAttack) || _player.IsBlocking() || _player.InEmote() ||
                _player.IsSwimming() || _player.IsAttached() || _player.InDodge() || _player.IsStaggering() ||
                RightItem?.GetValue(_player) != null || LeftItem?.GetValue(_player) != null) return;
            foreach (FingerPose pose in _fingerPoses)
            {
                if (pose.Bone == null) continue;
                pose.Original = pose.Bone.localRotation;
                pose.Applied = Quaternion.Slerp(pose.Original, pose.Curled, clawAttack ? 1f : 0.8f);
                pose.Bone.localRotation = pose.Applied;
                pose.HasApplied = true;
            }
        }

        private bool AttachBatWings(Transform spine)
        {
            GameObject prefab = ZNetScene.instance != null ? ZNetScene.instance.GetPrefab("Bat") : null;
            if (prefab == null) return false;
            foreach (SkinnedMeshRenderer source in prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (source.sharedMesh == null || source.sharedMesh.name != "Bat" ||
                    source.sharedMesh.subMeshCount != 1 || source.sharedMaterials.Length == 0) continue;
                var original = new Mesh { name = "BloodRageBakedBat" };
                _meshes.Add(original);
                source.BakeMesh(original);
                Vector3[] vertices = original.vertices;
                if (vertices.Length == 0) continue;
                var keep = new bool[vertices.Length];
                float bodyWidth = original.bounds.extents.x * 0.10f;
                for (int i = 0; i < vertices.Length; i++)
                    keep[i] = Mathf.Abs(vertices[i].x - original.bounds.center.x) > bodyWidth;
                var triangles = new List<int>();
                int[] indices = original.triangles;
                for (int i = 0; i < indices.Length; i += 3)
                    if (keep[indices[i]] && keep[indices[i + 1]] && keep[indices[i + 2]])
                    {
                        triangles.Add(indices[i]); triangles.Add(indices[i + 1]); triangles.Add(indices[i + 2]);
                        triangles.Add(indices[i + 2]); triangles.Add(indices[i + 1]); triangles.Add(indices[i]);
                    }
                if (triangles.Count == 0) continue;
                float scale = 2f / Mathf.Max(original.bounds.size.x, 0.0001f);
                for (int i = 0; i < vertices.Length; i++)
                {
                    Vector3 point = vertices[i] - original.bounds.center;
                    vertices[i] = new Vector3(point.x * scale, -point.y * scale + WingRoot.y, point.z * scale + WingRoot.z);
                }
                Vector3[] normals = original.normals;
                original.name = "BloodRageBatWings";
                original.vertices = vertices;
                original.triangles = triangles.ToArray();
                original.RecalculateBounds();
                if (normals.Length == vertices.Length)
                {
                    for (int i = 0; i < normals.Length; i++) normals[i] = new Vector3(normals[i].x, -normals[i].y, normals[i].z);
                    original.normals = normals;
                }
                Object.Destroy(_wing);
                _wing = new Material(source.sharedMaterials[0]) { name = "BloodRageBatWings" };
                AttachWings(spine, original);
                return true;
            }
            return false;
        }

        private void RefreshGlints(VisEquipment equipment)
        {
            if (_glint == null) return;
            var wanted = new HashSet<SkinnedMeshRenderer> { _body };
            foreach (FieldInfo field in ArmorFields)
            {
                object value = field?.GetValue(equipment);
                if (value is GameObject instance) Collect(instance, wanted);
                if (value is List<GameObject> instances)
                    foreach (GameObject item in instances) Collect(item, wanted);
            }
            var stale = new List<SkinnedMeshRenderer>();
            foreach (var pair in _glints)
                if (pair.Key == null || !wanted.Contains(pair.Key) || pair.Value == null || pair.Key.sharedMesh != pair.Value.sharedMesh)
                {
                    if (pair.Value != null) Object.Destroy(pair.Value.gameObject);
                    stale.Add(pair.Key);
                }
            foreach (var renderer in stale) _glints.Remove(renderer);
            foreach (var source in wanted)
            {
                if (source == null || source.sharedMesh == null || _glints.ContainsKey(source)) continue;
                var go = new GameObject("BloodRageGlint") { layer = source.gameObject.layer };
                go.transform.SetParent(source.transform, false);
                var copy = go.AddComponent<SkinnedMeshRenderer>();
                copy.sharedMesh = source.sharedMesh;
                copy.bones = source.bones;
                copy.rootBone = source.rootBone;
                copy.quality = source.quality;
                copy.updateWhenOffscreen = source.updateWhenOffscreen;
                copy.localBounds = source.localBounds;
                copy.shadowCastingMode = ShadowCastingMode.Off;
                copy.receiveShadows = false;
                var materials = new Material[source.sharedMesh.subMeshCount];
                for (int i = 0; i < materials.Length; i++) materials[i] = _glint;
                copy.sharedMaterials = materials;
                _glints.Add(source, copy);
            }
        }

        private static void Collect(GameObject instance, HashSet<SkinnedMeshRenderer> result)
        {
            if (instance == null) return;
            foreach (var renderer in instance.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                if (renderer.name != "BloodRageGlint") result.Add(renderer);
        }

        private Mesh ClawMesh()
        {
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            for (int ring = 0; ring < 6; ring++)
            for (int side = 0; side < 6; side++)
            {
                float t = ring / 5f, angle = side * Mathf.PI / 3f;
                float radius = 0.008f * Mathf.Pow(1f - t, 1.25f) + 0.00015f;
                vertices.Add(new Vector3(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius + t * t * ClawTip.y,
                    t * ClawTip.z));
            }
            for (int ring = 0; ring < 5; ring++)
            for (int side = 0; side < 6; side++)
            {
                int a = ring * 6 + side, b = ring * 6 + (side + 1) % 6;
                triangles.AddRange(new[] { a, b, a + 6, b, b + 6, a + 6 });
            }
            return Mesh("BloodRageClaw", vertices, triangles);
        }

        private Mesh WingsMesh()
        {
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            foreach (float side in new[] { -1f, 1f })
            {
                Vector3[] outline = {
                    new Vector3(0.08f, 0.1f, -0.15f), new Vector3(0.35f, 0.52f, -0.24f),
                    new Vector3(0.9f, 0.75f, -0.30f), new Vector3(1.4f, 0.45f, -0.35f),
                    new Vector3(1.02f, 0.32f, -0.28f), new Vector3(0.90f, -0.14f, -0.25f),
                    new Vector3(0.62f, 0.03f, -0.22f), new Vector3(0.48f, -0.47f, -0.20f),
                    new Vector3(0.26f, -0.22f, -0.17f), new Vector3(0.08f, -0.55f, -0.15f)
                };
                int start = vertices.Count;
                vertices.Add(new Vector3(side * 0.245f, 0.055f + WingRoot.y, -0.007f + WingRoot.z));
                foreach (Vector3 point in outline) vertices.Add(new Vector3(side * point.x * 0.7f,
                    point.y * 0.7f - 0.05f + WingRoot.y, (point.z + 0.22f) * 0.7f + WingRoot.z));
                for (int i = 0; i < outline.Length; i++)
                {
                    int a = start, b = start + 1 + i, c = start + 1 + (i + 1) % outline.Length;
                    triangles.AddRange(new[] { a, b, c, a, c, b });
                }
            }
            return Mesh("BloodRageWings", vertices, triangles);
        }

        private Mesh Mesh(string name, List<Vector3> vertices, List<int> triangles)
        {
            var mesh = new Mesh { name = name, vertices = vertices.ToArray(), triangles = triangles.ToArray(), uv = new Vector2[vertices.Count] };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            _meshes.Add(mesh);
            return mesh;
        }

        internal void Clear() => Clear(true);

        private void Clear(bool resetActivation)
        {
            _proportions.Clear();
            _rightTrailClaws = _leftTrailClaws = null;
            _aura = null;
            _rageLight = null;
            RestoreActivationPose();
            _activationPoses.Clear();
            if (resetActivation)
            {
                _wasActive = false;
                _activationTime = ActivationDuration;
            }
            RestoreFingerPose();
            _fingerPoses.Clear();
            foreach (var go in _objects) if (go != null) { go.SetActive(false); Object.Destroy(go); }
            foreach (var pair in _glints) if (pair.Value != null) { pair.Value.gameObject.SetActive(false); Object.Destroy(pair.Value.gameObject); }
            foreach (var mesh in _meshes) if (mesh != null) Object.Destroy(mesh);
            if (_ivory != null) Object.Destroy(_ivory);
            if (_wing != null) Object.Destroy(_wing);
            if (_glint != null) Object.Destroy(_glint);
            if (_glintTexture != null) Object.Destroy(_glintTexture);
            _glintTexture = null;
            if (_holdsTemplate) _glintTemplate.Release();
            _holdsTemplate = false;
            _objects.Clear(); _meshes.Clear(); _attachments.Clear(); _glints.Clear();
            _body = null; _bodyMesh = null; _ivory = _wing = _glint = null; _refreshAt = 0f;
            _wingMesh = null;
            _wingRest = _wingVertices = _wingRestNormals = _wingNormals = null;
            _hasWingMotion = false;
            _wingJumpPending = false;
            _wingJumpTime = 1f;
            _wingPhase = _wingSpeed = _wingTurn = _wingLift = 0f;
        }
    }
}
