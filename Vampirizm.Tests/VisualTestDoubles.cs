#nullable disable
// A managed lifecycle harness, not a Unity renderer. In particular it simulates
// material instantiation so regressions can be tested without launching Valheim.
namespace UnityEngine
{
    public class Object
    {
        public string name;
        public bool Destroyed;
        public static void Destroy(Object value) { if (value != null) value.Destroyed = true; }
        public static bool operator ==(Object a, Object b)
        {
            bool an = ReferenceEquals(a, null) || a.Destroyed;
            bool bn = ReferenceEquals(b, null) || b.Destroyed;
            return an || bn ? an == bn : ReferenceEquals(a, b);
        }
        public static bool operator !=(Object a, Object b) => !(a == b);
        public override bool Equals(object value) => ReferenceEquals(this, value);
        public override int GetHashCode() => System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(this);
    }

    public struct Color
    {
        public float r, g, b, a;
        public Color(float r, float g, float b, float a) { this.r = r; this.g = g; this.b = b; this.a = a; }
        public static Color white => new Color(1, 1, 1, 1);
    }

    public class Texture : Object { }

    public class Shader : Object
    {
        public static readonly Dictionary<string, Shader> Available = new();
        public bool isSupported = true;
        public readonly HashSet<string> Properties;
        public Shader(string name, params string[] properties) { this.name = name; Properties = new(properties); }
        public static Shader Find(string name) => Available.GetValueOrDefault(name);
    }

    public class Material : Object
    {
        public Shader shader;
        public int renderQueue;
        public string[] shaderKeywords = Array.Empty<string>();
        private readonly Dictionary<string, object> _properties = new();
        public Material(Shader shader) => this.shader = shader;
        public Material(Material source) { shader = source.shader; CopyPropertiesFromMaterial(source); }
        public bool HasProperty(string property) => shader.Properties.Contains(property);
        public void CopyPropertiesFromMaterial(Material source)
        {
            foreach (var pair in source._properties) _properties[pair.Key] = pair.Value;
            shaderKeywords = source.shaderKeywords.ToArray();
            renderQueue = source.renderQueue;
        }
        public Color GetColor(string property) => _properties.TryGetValue(property, out var value) ? (Color)value : Color.white;
        public void SetColor(string property, Color value) => _properties[property] = value;
        public Texture GetTexture(string property) => (Texture)_properties.GetValueOrDefault(property);
        public void SetTexture(string property, Texture value) => _properties[property] = value;
        public void SetInt(string property, int value) => _properties[property] = value;
        public int GetInt(string property) => (int)_properties[property];
        public void SetFloat(string property, float value) => _properties[property] = value;
        public void SetOverrideTag(string key, string value) { }
        public void EnableKeyword(string value) => shaderKeywords = shaderKeywords.Append(value).ToArray();
    }

    public class Renderer : Object
    {
        private Material[] _materials = Array.Empty<Material>();
        private bool _instanced;
        public bool FailOnNextAssignment;
        public bool forceRenderingOff;
        public Material[] sharedMaterials
        {
            get => _materials.ToArray();
            set
            {
                if (FailOnNextAssignment) { FailOnNextAssignment = false; throw new Exception("Simulated renderer error"); }
                _materials = value.ToArray();
                _instanced = false;
            }
        }
        public Material[] materials
        {
            get
            {
                if (!_instanced) _materials = _materials.Select(m => m == null ? null : new Material(m)).ToArray();
                _instanced = true;
                return _materials.ToArray();
            }
        }
    }

    public class MeshRenderer : Renderer { }
    public class SkinnedMeshRenderer : Renderer { }
    public class ParticleSystemRenderer : Renderer { }

    public class Camera : Object
    {
        public static event Action<Camera> onPreCull;
        public static event Action<Camera> onPostRender;
        public void Begin() => onPreCull?.Invoke(this);
        public void End() => onPostRender?.Invoke(this);
        public static int Subscribers => (onPreCull?.GetInvocationList().Length ?? 0) + (onPostRender?.GetInvocationList().Length ?? 0);
    }
    public static class Time { public static int frameCount; }
}

namespace UnityEngine.Rendering
{
    public enum BlendMode { SrcAlpha = 5, OneMinusSrcAlpha = 10 }
    public enum BlendOp { Add = 0 }
    public enum CompareFunction { LessEqual = 4 }
    public enum CullMode { Off = 0 }
    public enum RenderQueue { Transparent = 3000 }
}

public partial class Player : Character
{
    public static Player m_localPlayer;
    public readonly List<UnityEngine.Renderer> Renderers = new();
    public void GetComponentsInChildren(bool inactive, List<UnityEngine.Renderer> result)
        => result.AddRange(Renderers.Where(r => r != null));
}

namespace Vampirizm
{
    internal static class Plugin
    {
        internal static readonly List<string> Warnings = new();
        internal static readonly List<string> Messages = new();
        internal static void Warn(string message) => Warnings.Add(message);
        internal static void LogInfo(string message) => Messages.Add(message);
    }
}

namespace SoftReferenceableAssets
{
    public enum LoadResult { Succeeded, Failed, Aborted }

    public sealed class TestAsset<T> where T : UnityEngine.Object
    {
        public T Value;
        public int References, Loads, Releases;
        public LoadResult Result = LoadResult.Succeeded;
        public Action OnRelease;
    }

    public struct SoftReference<T> where T : UnityEngine.Object
    {
        private readonly TestAsset<T> _asset;
        public SoftReference(TestAsset<T> asset) => _asset = asset;
        public bool IsValid => _asset != null;
        public T Asset => _asset.References > 0 && _asset.Result == LoadResult.Succeeded
            ? _asset.Value : throw new Exception("Asset read without a successful load");
        public LoadResult Load()
        {
            // Match the game's loader: failed loads also increment the reference count.
            _asset.References++;
            _asset.Loads++;
            return _asset.Result;
        }
        public void Release()
        {
            _asset.OnRelease?.Invoke();
            _asset.Releases++;
            if (--_asset.References < 0) throw new Exception("SoftRef released more than loaded");
        }
    }
}

namespace Jotunn.Managers
{
    public sealed class AssetManager
    {
        public static readonly AssetManager Instance = new();
        public bool Ready = true;
        private readonly Dictionary<(Type, string), object> _assets = new();
        public bool IsReady() => Ready;
        public void Reset() { Ready = true; _assets.Clear(); }
        public SoftReferenceableAssets.TestAsset<T> Register<T>(string name, T value) where T : UnityEngine.Object
        {
            var asset = new SoftReferenceableAssets.TestAsset<T> { Value = value };
            _assets[(typeof(T), name)] = asset;
            return asset;
        }
        public SoftReferenceableAssets.SoftReference<T> GetSoftReference<T>(string name) where T : UnityEngine.Object
        {
            if (!Ready) throw new Exception("Asset loader used before initialization");
            return _assets.TryGetValue((typeof(T), name), out var asset)
                ? new SoftReferenceableAssets.SoftReference<T>((SoftReferenceableAssets.TestAsset<T>)asset) : default;
        }
    }
}
