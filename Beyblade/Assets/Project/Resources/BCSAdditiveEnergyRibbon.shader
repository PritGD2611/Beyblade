Shader "BeybladeCombat/Additive Energy Ribbon"
{
    Properties
    {
        _Gain ("HDR gain", Range(0,4)) = 2.6
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Name "EnergyRibbon"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend One One
            ZWrite Off
            ZTest LEqual
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Gain;
            CBUFFER_END
            struct Attributes
            {
                float4 positionOS : POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
            };
            Varyings vert(Attributes input)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.color = input.color;
                o.uv = input.uv;
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                float edge = saturate(1.0 - abs(i.uv.y * 2.0 - 1.0));
                float falloff = edge * edge;
                float core = pow(edge, 7.0);
                float3 rgb = (i.color.rgb * falloff + float3(1.0,0.95,0.85) * core * 0.28)
                    * i.color.a * _Gain;
                return half4(rgb, 0.0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
