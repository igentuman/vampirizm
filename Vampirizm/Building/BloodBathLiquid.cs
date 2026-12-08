using UnityEngine;

namespace Vampirizm.Building
{
    internal sealed class BloodBathLiquid : MonoBehaviour
    {
        private const float RippleScale = 1.8f;
        private static readonly int MainUv = Shader.PropertyToID("_MainTex_ST");
        private MeshRenderer _surface;
        private MaterialPropertyBlock _properties;

        internal static void Configure(MeshRenderer surface, Shader shader)
        {
            var blood = new Material(shader)
            {
                name = "Blood Bath liquid",
                color = new Color(.55f, .025f, .052f),
                mainTexture = CreateRippleTexture(),
                mainTextureScale = Vector2.one * RippleScale
            };
            blood.SetFloat("_Glossiness", .64f);
            blood.SetFloat("_AddRain", 0f);
            blood.SetColor("_EmissionColor", new Color(.10f, .002f, .007f));
            blood.SetTexture("_EmissionMap", blood.mainTexture);
            blood.SetTexture("_BumpMap", surface.sharedMaterial.GetTexture("_Normal"));
            blood.SetFloat("_BumpScale", .55f);
            blood.EnableKeyword("_NORMALMAP");
            surface.sharedMaterial = blood;
            surface.gameObject.AddComponent<BloodBathLiquid>();
        }

        private static Texture2D CreateRippleTexture()
        {
            const int size = 64;
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = 2f * Mathf.PI * x / size;
                float v = 2f * Mathf.PI * y / size;
                float folds = Mathf.Sin(2f * u + v + Mathf.Sin(2f * v - u));
                float ripples = Mathf.Sin(3f * v + u + 2f * folds);
                byte brightness = (byte)(183f + 32f * folds + 22f * ripples);
                pixels[y * size + x] = new Color32(brightness, brightness, brightness, 255);
            }

            var texture = new Texture2D(size, size, TextureFormat.RGBA32, true) { name = "Blood Bath ripples" };
            texture.SetPixels32(pixels);
            texture.Apply(true, true);
            return texture;
        }

        private void Awake()
        {
            _surface = GetComponent<MeshRenderer>();
            _properties = new MaterialPropertyBlock();
        }

        private void LateUpdate()
        {
            if (!_surface.isVisible) return;

            float time = Time.time;
            _surface.GetPropertyBlock(_properties);
            _properties.SetVector(MainUv, new Vector4(RippleScale, RippleScale,
                Mathf.Repeat(time * .15f, 1f), Mathf.Repeat(time * .06f, 1f)));
            _surface.SetPropertyBlock(_properties);
        }
    }
}
