Shader "BeybladeCombat/Preview Studio"
{
    Properties
    {
        _Tint ("Accent", Color) = (0.2,0.72,1,1)
        _Gain ("Brightness", Range(0,1)) = 0.2
        _Mode ("Effect type", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend SrcAlpha One
            ZWrite Off
            ZTest LEqual
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Tint;
                float _Gain;
                float _Mode;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings vert(Attributes i)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(i.positionOS.xyz);
                o.uv = i.uv;
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                float2 p = i.uv * 2.0 - 1.0;
                float shape;
                if (_Mode < .5)
                {
                    // Faded elliptical reflection and a narrower softbox strip.
                    float ellipse = saturate(1.0 - dot(p,p));
                    float stripe = saturate(1.0 - abs(p.x)*3.5) * ellipse;
                    shape = ellipse*ellipse*.58 + stripe*stripe*.42;
                }
                else if (_Mode < 1.5)
                {
                    float fade = sin(saturate(i.uv.y) * 3.14159265);
                    shape = fade*fade * (.18 + .12*cos(i.uv.x*37.6991118));
                }
                else
                {
                    // Soft diamond sparks, with a tiny white-hot centre.
                    float diamond = saturate(1.0 - abs(p.x) - abs(p.y));
                    shape = diamond*diamond;
                }
                float3 tint = lerp(_Tint.rgb, float3(1,1,1), _Mode >= 1.5 ? shape*.45 : .08);
                return half4(tint, saturate(shape * _Gain));
            }
            ENDHLSL
        }
    }
    Fallback Off
}
