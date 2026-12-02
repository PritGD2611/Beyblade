Shader "BeybladeCombat/Soft Atmosphere"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend One One
            ZWrite Off
            ZTest LEqual
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Attributes { float4 positionOS : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.color = v.color; o.uv = v.uv;
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                // Analytic soft footprint, no sampled depth or external texture.
                float2 p = i.uv * 2.0 - 1.0;
                float fade = saturate(1.0 - dot(p,p));
                return half4(i.color.rgb * i.color.a * fade * fade, 0.0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
