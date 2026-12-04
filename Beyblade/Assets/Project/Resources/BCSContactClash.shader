Shader "BeybladeCombat/Contact Clash"
{
    Properties
    {
        _Shape ("Flash / ring / seam / star", Float) = 0
        _Tint ("Team A", Color) = (.16,.8,1,1)
        _Second ("Team B", Color) = (1,.45,.1,1)
        _Gain ("HDR gain", Float) = 1
        _Phase ("Visual time", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+12" "RenderType"="Transparent" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend One One
            ZWrite Off ZTest LEqual Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float4 _Tint,_Second;
            float _Shape,_Gain,_Phase;
            CBUFFER_END
            struct Attributes { float4 positionOS:POSITION; float2 uv:TEXCOORD0; };
            struct Varyings { float4 positionCS:SV_POSITION; float2 uv:TEXCOORD0; };
            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionCS=TransformObjectToHClip(v.positionOS.xyz);
                o.uv=v.uv*2-1;
                return o;
            }
            half4 Frag(Varyings i):SV_Target
            {
                float2 p=i.uv;
                float r=length(p);
                float edge=saturate(1-r);
                float3 team=lerp(_Tint.rgb,_Second.rgb,smoothstep(-.65,.65,p.x));
                float3 hot=float3(1,.95,.78);
                float mask=0;
                if (_Shape<.5)
                {
                    mask=edge*edge;
                    team=lerp(team,hot,mask);
                }
                else if (_Shape<1.5)
                {
                    float aa=max(fwidth(r),.004);
                    mask=(1-smoothstep(.035,.075+aa,abs(r-.78))) * (1-smoothstep(.9,1,r));
                    mask+=.25*(1-smoothstep(.02,.05+aa,abs(r-.59)));
                    team=lerp(team,hot,.48);
                }
                else if (_Shape<2.5)
                {
                    float x=abs(p.x);
                    float y=abs(p.y);
                    mask=pow(saturate(1-x),4)*pow(saturate(1-y),1.5);
                    team=lerp(team,hot,pow(mask,.5));
                }
                else
                {
                    float angle=atan2(p.y,p.x);
                    float ray=pow(abs(cos(angle*5+sin(angle*3)*.2)),14);
                    float longRay=pow(abs(cos(angle*2+.4)),30);
                    float radial=saturate(1-r);
                    float core=pow(radial,8);
                    float spikes=(ray*.8+longRay*.6)*pow(radial,1.15);
                    // Two short jagged electrical branches in team color, contained in the flash.
                    float arc=1-smoothstep(.018,.045,abs(p.y-.12*sin(p.x*35+_Phase*40)));
                    float arc2=1-smoothstep(.018,.045,abs(p.x-.14*sin(p.y*29-_Phase*38)));
                    float lightning=(arc+arc2)*radial*.38*smoothstep(.08,.26,r);
                    mask=(core+spikes+lightning)*(1-smoothstep(.82,1,r));
                    team=lerp(team,hot,saturate(core+spikes*.8));
                }
                return half4(team*mask*_Gain,0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
