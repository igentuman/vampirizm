using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Vampirizm.Creatures
{
    internal sealed class SerpentHeads
    {
        private readonly Transform _root;
        private readonly SkinnedMeshRenderer _source;
        private readonly Transform[] _bones;
        private readonly float[] _spread;
        private readonly Transform[][] _copies = new Transform[2][];
        private readonly GameObject[] _branches = new GameObject[2];
        private readonly Transform[] _mouths = new Transform[2];
        private readonly Vector3[] _motion = new Vector3[2];
        private readonly Transform _neck;
        private readonly int _jaw;

        internal static Mesh CreateNeckMesh(SkinnedMeshRenderer source)
        {
            if (source == null || source.sharedMesh == null || !source.sharedMesh.isReadable)
                throw new InvalidOperationException("The serpent's skinned mesh is not readable.");
            Transform neck = Array.Find(source.bones, bone => bone != null && bone.name == "Tail2");
            if (neck == null || Array.Find(source.bones, bone => bone != null && bone.name == "Head") == null)
                throw new InvalidOperationException("The serpent's neck/head skeleton has changed.");
            bool[] front = Array.ConvertAll(source.bones, bone => bone == neck || bone.IsChildOf(neck));
            var weights = source.sharedMesh.boneWeights;
            var include = new bool[weights.Length];
            for (int i = 0; i < weights.Length; i++)
            {
                BoneWeight w = weights[i];
                float sum = (front[w.boneIndex0] ? w.weight0 : 0) + (front[w.boneIndex1] ? w.weight1 : 0) +
                    (front[w.boneIndex2] ? w.weight2 : 0) + (front[w.boneIndex3] ? w.weight3 : 0);
                include[i] = sum > .01f;
            }
            Mesh mesh = Object.Instantiate(source.sharedMesh);
            mesh.name = "Vampirizm serpent neck and head";
            mesh.hideFlags = HideFlags.DontUnloadUnusedAsset;
            for (int submesh = 0; submesh < mesh.subMeshCount; submesh++)
            {
                int[] sourceTriangles = source.sharedMesh.GetTriangles(submesh);
                var triangles = new List<int>();
                for (int i = 0; i < sourceTriangles.Length; i += 3)
                    if (include[sourceTriangles[i]] && include[sourceTriangles[i + 1]] && include[sourceTriangles[i + 2]])
                    {
                        triangles.Add(sourceTriangles[i]);
                        triangles.Add(sourceTriangles[i + 1]);
                        triangles.Add(sourceTriangles[i + 2]);
                    }
                mesh.SetTriangles(triangles.ToArray(), submesh);
            }
            if (mesh.triangles.Length == 0) { Object.Destroy(mesh); throw new InvalidOperationException("No serpent neck triangles found."); }
            return mesh;
        }

        internal SerpentHeads(Character character, Mesh mesh)
        {
            _root = character.transform;
            _source = character.GetComponentInChildren<SkinnedMeshRenderer>(true);
            _bones = _source.bones;
            _neck = Array.Find(_bones, bone => bone.name == "Tail2");
            _jaw = Array.FindIndex(_bones, bone => bone.name == "Bone.004");
            if (_jaw < 0) _jaw = Array.FindIndex(_bones, bone => bone.name == "Head");
            _spread = new float[_bones.Length];
            Transform head = Array.Find(_bones, bone => bone.name == "Head");
            for (int i = 0; i < _bones.Length; i++)
                _spread[i] = _bones[i] == head || _bones[i].IsChildOf(head) ? 1f :
                    _bones[i].name == "Tail1" ? .65f : _bones[i].name == "Tail2" ? .2f : 0f;
            var random = new System.Random(_root.GetInstanceID());
            for (int side = 0; side < 2; side++)
            {
                _motion[side] = new Vector3((float)random.NextDouble() * Mathf.PI * 2f + side * Mathf.PI,
                    .65f + (float)random.NextDouble() * .5f, .8f + (float)random.NextDouble() * .4f);
                var branch = new GameObject(side == 0 ? "Serpent poison neck" : "Serpent frost neck");
                _branches[side] = branch;
                branch.transform.SetParent(_source.transform.parent, false);
                branch.transform.localPosition = _source.transform.localPosition;
                branch.transform.localRotation = _source.transform.localRotation;
                branch.transform.localScale = _source.transform.localScale;
                var renderer = branch.AddComponent<SkinnedMeshRenderer>();
                renderer.sharedMesh = mesh;
                renderer.sharedMaterials = _source.sharedMaterials;
                renderer.shadowCastingMode = _source.shadowCastingMode;
                renderer.receiveShadows = _source.receiveShadows;
                renderer.updateWhenOffscreen = true;
                _copies[side] = new Transform[_bones.Length];
                for (int i = 0; i < _bones.Length; i++)
                {
                    Transform bone = new GameObject(_bones[i].name + " mirror").transform;
                    bone.SetParent(branch.transform, false);
                    _copies[side][i] = bone;
                }
                renderer.bones = _copies[side];
                renderer.rootBone = _copies[side][0];
                var mouth = new GameObject(side == 0 ? SerpentHalloween.PoisonMouth : SerpentHalloween.FrostMouth);
                mouth.layer = _root.gameObject.layer;
                mouth.transform.SetParent(character.GetVisual().transform, false);
                _mouths[side] = mouth.transform;
                var collider = mouth.AddComponent<SphereCollider>();
                collider.radius = .5f;
                collider.center = Vector3.back * .4f;
                branch.SetActive(false);
                mouth.SetActive(false);
            }
        }

        internal void Update(float growth)
        {
            for (int side = 0; side < 2; side++)
            {
                bool visible = growth > .01f;
                _branches[side].SetActive(visible);
                _mouths[side].gameObject.SetActive(visible);
                float offset = (side == 0 ? -1f : 1f) * 2.25f * _root.lossyScale.x * growth;
                float setback = .75f * _root.lossyScale.z * growth;
                Vector3 displacement = _root.right * offset - _root.forward * setback;
                Vector3 motion = _motion[side];
                float phase = Time.time * motion.y + motion.x;
                float strength = motion.z * growth;
                Quaternion turn = Quaternion.Euler(new Vector3(
                    Mathf.Sin(phase * .83f + 1.2f) * 5f,
                    Mathf.Sin(phase) * 9f,
                    Mathf.Sin(phase * 1.27f + .6f) * 3f) * strength);
                Vector3 sway = _root.TransformVector(new Vector3(
                    Mathf.Sin(phase * .71f + .8f) * .16f,
                    Mathf.Sin(phase * 1.13f) * .22f,
                    Mathf.Sin(phase * .91f + 2f) * .12f) * strength);
                Vector3 pivot = _neck.position;
                Quaternion rootRotation = _root.rotation;
                Quaternion inverseRootRotation = Quaternion.Inverse(rootRotation);
                Vector3 parentScale = _branches[side].transform.lossyScale;
                for (int i = 0; i < _bones.Length; i++)
                {
                    Transform source = _bones[i], copy = _copies[side][i];
                    float spread = _spread[i];
                    Quaternion rotation = rootRotation * Quaternion.Slerp(Quaternion.identity, turn, spread) * inverseRootRotation;
                    copy.SetPositionAndRotation(pivot + rotation * (source.position - pivot) + (displacement + sway) * spread,
                        rotation * source.rotation);
                    Vector3 scale = source.lossyScale;
                    copy.localScale = new Vector3(scale.x / parentScale.x, scale.y / parentScale.y, scale.z / parentScale.z);
                }
                Transform jaw = _copies[side][_jaw];
                _mouths[side].SetPositionAndRotation(jaw.position, _root.rotation);
            }
        }

        internal void Destroy()
        {
            foreach (GameObject branch in _branches) if (branch != null) Object.Destroy(branch);
            foreach (Transform mouth in _mouths) if (mouth != null) Object.Destroy(mouth.gameObject);
        }
    }
}
