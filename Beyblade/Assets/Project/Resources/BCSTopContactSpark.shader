Shader "BeybladeCombat/Ground Contact Spark"
{
    Properties { _Gain ("HDR heat gain", Range(1,4)) = 2.8 }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Name "ContactSpark"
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
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
            };
            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.color = input.color;
                output.uv = input.uv;
                return output;
            }
            half4 frag(Varyings input) : SV_Target
            {
                // Both ends taper to zero, so even a stretched quad never exposes square corners.
                float2 p = abs(input.uv * 2.0 - 1.0);
                float shape = saturate(1.0 - dot(p, p));
                float core = shape * shape;
                return half4(input.color.rgb * (core * input.color.a * _Gain), 0.0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
