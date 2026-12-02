Shader "BeybladeCombat/Impact Dust"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-5" "RenderType"="Transparent" }
        Pass
        {
            Name "ImpactDust"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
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
            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.color = v.color;
                o.uv = v.uv;
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                // Three broad lobes give a soft irregular footprint without a texture or hard edges.
                float2 p = i.uv * 2.0 - 1.0;
                float edge = saturate(1.0 - dot(p,p));
                float a = saturate(1.0 - 1.6 * dot(p + float2(.21,.16),p + float2(.21,.16)));
                float b = saturate(1.0 - 2.0 * dot(p - float2(.26,.12),p - float2(.26,.12)));
                float density = edge * edge * (.35 + .35*a + .30*b);
                return half4(i.color.rgb, i.color.a * density);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
