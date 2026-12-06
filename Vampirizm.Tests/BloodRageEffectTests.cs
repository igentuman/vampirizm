using UnityEngine;
using UnityEngine.Rendering;
using Vampirizm.Visuals;

internal static class BloodRageEffectTests
{
    internal static readonly (string Name, Action Run)[] Cases =
    {
        ("Rage ribbons fade transparently without inheriting blood cutout, depth writes or custom vertex streams", () =>
        {
            var source = new Material(new Shader("Particles/Standard Surface2", "_Color", "_Glossiness"));
            source.shaderKeywords = new[] { "_ALPHATEST_ON", "_NORMALMAP", "_REQUIRE_UV2", "_FADING_ON", "_DISTORTION_ON" };
            source.SetInt("_ZWrite", 1);
            source.renderQueue = 2450;
            var ribbon = new Material(source);
            BloodRageEffectMaterial.Configure(ribbon);
            Check(ribbon.shaderKeywords.SequenceEqual(new[] { "_ALPHABLEND_ON" }));
            Check(ribbon.GetInt("_ZWrite") == 0);
            Check(ribbon.GetInt("_ZTest") == (int)CompareFunction.LessEqual);
            Check(ribbon.GetInt("_SrcBlend") == (int)BlendMode.SrcAlpha);
            Check(ribbon.GetInt("_DstBlend") == (int)BlendMode.OneMinusSrcAlpha);
            Check(ribbon.GetInt("_Cull") == (int)CullMode.Off);
            Check(ribbon.renderQueue == (int)RenderQueue.Transparent);
            // Leave native blood and other effects alone; only configure our cloned material.
            Check(source.GetInt("_ZWrite") == 1 && source.renderQueue == 2450);
            Check(source.shaderKeywords.Contains("_ALPHATEST_ON"));
        }),
        ("Rage transparency configuration tolerates fallback shaders and repeated setup", () =>
        {
            var material = new Material(new Shader("Sprites/Default"));
            BloodRageEffectMaterial.Configure(material);
            BloodRageEffectMaterial.Configure(material);
            Check(material.shaderKeywords.SequenceEqual(new[] { "_ALPHABLEND_ON" }));
            Check(material.GetInt("_ZWrite") == 0 && material.renderQueue == 3000);
        })
    };

    private static void Check(bool condition)
    {
        if (!condition) throw new Exception("Blood Rage material regression");
    }
}
