// 训练场粒子的 URP 材质，支持贴图透明度、滚动遮罩与可配置混合模式。
Shader "Demo/Training Particle"
{
    Properties
    {
        // 粒子形状纹理，从红通道与 Alpha 共同计算遮盖量。
        _BaseMap("Original texture",2D)="white"{}
        // 可滚动采样的遮罩纹理，从红通道取遮罩值。
        _MaskMap("Original mask",2D)="white"{}
        // HDR 色调，在顶点阶段和粒子顶点色相乘。
        [HDR]_BaseColor("Original tint",Color)=(1,1,1,1)
        // 控制是否把遮罩乘进透明度。
        _UseMask("Use source mask",Float)=0
        // 遮罩沿 UV 横向滚动的速度。
        _MaskUSpeed("Source mask scroll",Float)=0
        // 材质指定源颜色混合因子，可适配不同粒子素材的混合方式。
        [Enum(UnityEngine.Rendering.BlendMode)]_SrcBlend("Source blend",Float)=1
        // 材质指定与背景颜色混合的因子。
        [Enum(UnityEngine.Rendering.BlendMode)]_DstBlend("Destination blend",Float)=10
    }
    SubShader
    {
        Tags{"RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent"}
        Pass
        {
            Blend [_SrcBlend] [_DstBlend]
            ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_BaseMap);SAMPLER(sampler_BaseMap);
            TEXTURE2D(_MaskMap);SAMPLER(sampler_MaskMap);
            CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST,_BaseColor;float _UseMask,_MaskUSpeed;
            CBUFFER_END
            // 网格输入是模型位置、顶点色和 UV。Varyings 输出裁剪空间位置与插值后的颜色、UV。
            struct Attributes{float4 positionOS:POSITION;float4 color:COLOR;float2 uv:TEXCOORD0;};
            struct Varyings{float4 positionCS:SV_POSITION;float4 color:COLOR;float2 uv:TEXCOORD0;};
            Varyings vert(Attributes v){Varyings o;o.positionCS=TransformObjectToHClip(v.positionOS.xyz);o.color=v.color*_BaseColor;o.uv=TRANSFORM_TEX(v.uv,_BaseMap);return o;}
            half4 frag(Varyings i):SV_Target{
                half4 tex=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv);
                // These exported atlases have opaque alpha; their luminous shape is in RGB.
                half4 c=half4(i.color.rgb,tex.r*tex.a*i.color.a);
                // 遮罩沿 U 轴滚动，启用时调制透明度，输出前再预乘 RGB。
                half mask=SAMPLE_TEXTURE2D(_MaskMap,sampler_MaskMap,i.uv+float2(_Time.y*_MaskUSpeed,0)).r;
                c.a*=lerp(1,mask,_UseMask);c.rgb*=c.a;return c;
            }
            ENDHLSL
        }
    }
}
