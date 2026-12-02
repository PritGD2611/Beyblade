Shader "BeybladeCombat/Surge Energy"
{
    Properties
    {
        _Primary("Primary",Color)=(.05,.65,1,1)
        _Secondary("Secondary",Color)=(.9,.98,1,1)
        _Gain("Gain",Float)=1
        _Clock("Clock",Float)=0
        _Mode("Beam / luminous mesh",Float)=0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend One One ZWrite Off Cull Off ZTest LEqual
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float4 _Primary,_Secondary;
            float _Gain,_Clock,_Mode;
            CBUFFER_END
            struct Attributes {float4 positionOS:POSITION;float4 color:COLOR;float2 uv:TEXCOORD0;};
            struct Varyings {float4 positionCS:SV_POSITION;float4 color:COLOR;float2 uv:TEXCOORD0;};
            Varyings vert(Attributes v){Varyings o;o.positionCS=TransformObjectToHClip(v.positionOS.xyz);o.color=v.color;o.uv=v.uv;return o;}
            half4 frag(Varyings i):SV_Target
            {
                float2 uv=i.uv;
                float3 rgb=lerp(_Primary.rgb,_Secondary.rgb,saturate(i.color.r));
                float alpha=i.color.a;
                if(_Mode<.5)
                {
                    // Crossed soft beam panels: high-frequency scrolling streaks are
                    // bounded, leaving a continuous white-hot central core.
                    float x=abs(uv.x*2-1),edge=saturate(1-x);
                    float bands=.63+.37*sin(uv.y*38-_Clock*13+sin(uv.x*19)*2);
                    float ray=.58+.42*sin(uv.x*73+sin(uv.y*11-_Clock*4));
                    float core=pow(edge,8);
                    float endFade=smoothstep(0,.035,uv.y)*(1-smoothstep(.75,1,uv.y));
                    rgb=_Primary.rgb*edge*edge*bands*ray+_Secondary.rgb*core*1.6;
                    alpha*=endFade;
                }
                return half4(rgb*alpha*_Gain,0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
