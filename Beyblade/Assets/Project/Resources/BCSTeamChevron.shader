Shader "BeybladeCombat/Team Chevron"
{
    Properties
    {
        _Tint ("Team color", Color) = (0.19,0.94,1,1)
        _Gain ("HDR core gain", Range(1,2)) = 1.4
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+20" "RenderType"="Transparent" }
        Pass
        {
            Name "TeamChevron"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend SrcAlpha OneMinusSrcAlpha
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
            CBUFFER_END
            struct Attributes
            {
                float4 positionOS : POSITION;
                float4 color : COLOR;
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 color : COLOR;
            };
            Varyings vert(Attributes input)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.color = input.color;
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                // Mesh vertex alpha defines halo/outline/core; the outline remains
                // near-black under either team tint to maintain contrast.
                return half4(i.color.rgb * _Tint.rgb * _Gain, i.color.a);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
