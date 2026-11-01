using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace Vampirizm.Visuals
{
    internal static class BloodRageEffectMaterial
    {
        internal static void Configure(Material material)
        {
            material.shaderKeywords = Array.Empty<string>();
            material.SetFloat("_Mode", 2f);
            material.SetInt("_BlendOp", (int)BlendOp.Add);
            material.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            material.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            material.SetInt("_ZWrite", 0);
            material.SetInt("_ZTest", (int)CompareFunction.LessEqual);
            material.SetInt("_Cull", (int)CullMode.Off);
            material.EnableKeyword("_ALPHABLEND_ON");
            material.SetOverrideTag("RenderType", "Transparent");
            material.renderQueue = (int)RenderQueue.Transparent;
            if (material.HasProperty("_Color")) material.SetColor("_Color", Color.white);
            if (material.HasProperty("_TintColor")) material.SetColor("_TintColor", Color.white);
            foreach (string property in new[] { "_Glossiness", "_Metallic", "_SoftParticlesEnabled", "_CameraFadingEnabled", "_DistortionEnabled" })
                if (material.HasProperty(property)) material.SetFloat(property, 0f);
        }
    }
}
