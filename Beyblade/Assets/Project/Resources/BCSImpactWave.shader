Shader "BeybladeCombat/Impact Wave"
{
    Properties
    {
        _Shape ("Core / floor / vertical", Float) = 0
        _Primary ("Primary team", Color) = (.16,.78,1,1)
        _Secondary ("Secondary team", Color) = (1,.58,.12,1)
        _Gain ("HDR gain", Float) = 1
        _Width ("Ring width", Range(.02,.2)) = .1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+10" "RenderType"="Transparent" }
        Pass
        {
            Name "ImpactWave"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend One One
            ZWrite Off ZTest LEqual Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float4 _Primary,_Secondary;
            float _Shape,_Gain,_Width;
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
            float Band(float r,float center,float width,float aa)
            {
                return (1-smoothstep(width,width+aa,abs(r-center)))*saturate(width*2/aa);
            }
            half4 Frag(Varyings i):SV_Target
            {
                float r=length(i.uv);
                float aa=max(fwidth(r),.002);
                // Different sides retain the two team hues instead of making a muddy blend.
                float3 team=lerp(_Primary.rgb,_Secondary.rgb,smoothstep(-.45,.45,i.uv.x));
                float mask=0;
                float3 tint=team;
                if(_Shape<.5)
                {
                    // Compact soft core: fully transparent at the quad boundary.
                    float falloff=saturate(1-r);
                    mask=falloff*falloff;
                    tint=lerp(team,float3(1,.97,.9),pow(falloff,2));
                }
                else
                {
                    float main=Band(r,.78,_Width,aa);
                    float halo=Band(r,.78,_Width*1.8,aa)*.23;
                    float inner=Band(r,.59,_Width*.45,aa)*(_Shape<1.5?.34:.14);
                    float edge=1-smoothstep(.92,1,r);
                    mask=(main+halo+inner)*edge;
                    tint=lerp(team,float3(1,.94,.82),main*.30);
                }
                return half4(tint*mask*_Gain,0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
