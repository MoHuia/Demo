using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// 为预览角色设置独立的灯光分组和中性环境光
/// </summary>
[ExecuteAlways]
public sealed class CharacterPreviewLighting : MonoBehaviour
{
    [SerializeField, Range(0f, 1f)] private float ambientIntensity = 0.5f;

    private struct SavedRenderer
    {
        public Renderer renderer;
        public uint layerMask;
        public LightProbeUsage probeUsage;
        public MaterialPropertyBlock properties;
    }

    private SavedRenderer[] m_savedRenderers;

    private void OnEnable()
    {
        Renderer[] renderers = GetComponentsInChildren<Renderer>(true);
        m_savedRenderers = new SavedRenderer[renderers.Length];

        // 缓存原始渲染设置，关闭预览时还原
        for (int i = 0; i < renderers.Length; i++)
        {
            var properties = new MaterialPropertyBlock();
            renderers[i].GetPropertyBlock(properties);
            m_savedRenderers[i] = new SavedRenderer
            {
                renderer = renderers[i],
                layerMask = renderers[i].renderingLayerMask,
                probeUsage = renderers[i].lightProbeUsage,
                properties = properties
            };
        }

        ApplyLighting();
    }

    private void OnValidate()
    {
        if (isActiveAndEnabled && m_savedRenderers != null) ApplyLighting();
    }

    private void ApplyLighting()
    {
        // Unity 用 SH 数据保存环境光，这里只填入中性的白色光照
        var ambient = new SphericalHarmonicsL2();
        ambient.AddAmbientLight(Color.white * ambientIntensity);

        var coefficients = new[] { ambient };
        var occlusion = new[] { Vector4.one };

        foreach (SavedRenderer saved in m_savedRenderers)
        {
            Renderer target = saved.renderer;
            if (target == null) continue;

            // 2 对应 Light Layer 1，和相机使用的 CharacterPreview Layer 是两套分组
            target.renderingLayerMask = 2;
            target.lightProbeUsage = LightProbeUsage.CustomProvided;

            // 属性块只作用于这个 Renderer，不会修改共用的材质资源
            var properties = new MaterialPropertyBlock();
            target.GetPropertyBlock(properties);
            properties.CopySHCoefficientArraysFrom(coefficients);
            properties.CopyProbeOcclusionArrayFrom(occlusion);
            target.SetPropertyBlock(properties);
        }
    }

    private void OnDisable()
    {
        if (m_savedRenderers == null) return;

        foreach (SavedRenderer saved in m_savedRenderers)
        {
            if (saved.renderer == null) continue;
            saved.renderer.renderingLayerMask = saved.layerMask;
            saved.renderer.lightProbeUsage = saved.probeUsage;
            saved.renderer.SetPropertyBlock(saved.properties);
        }

        m_savedRenderers = null;
    }
}
