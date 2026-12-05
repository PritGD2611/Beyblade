Shader "BeybladeCombat/Arena Alloy"
{
    Properties
    {
        _BaseColor ("Alloy color", Color) = (.12,.17,.23,1)
        _Primary ("Primary circuit", Color) = (.12,.72,.95,1)
        _Secondary ("Secondary circuit", Color) = (1,.46,.12,1)
        _Metallic ("Metallic", Range(0,1)) = .62
        _Smoothness ("Smoothness", Range(0,1)) = .64
        _Wear ("Wear", Range(0,1)) = .30
        _PatternGain ("Floor circuits", Range(0,2)) = .45
        _RingGain ("HDR edge gain", Range(0,3)) = 1.55
        _ArenaRadius ("Arena radius", Float) = 4.8
        _SurfaceMode ("Floor / Alloy / Rim / Trim", Float) = 0
        [HideInInspector] _ArenaClock ("Presentation clock", Float) = 0
        [HideInInspector] _TopA ("Top A", Vector) = (0,0,0,0)
        [HideInInspector] _TopB ("Top B", Vector) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
        float4 _BaseColor, _Primary, _Secondary;
        float _Metallic, _Smoothness, _Wear, _PatternGain, _RingGain, _ArenaRadius, _SurfaceMode, _ArenaClock;
        float4 _TopA, _TopB;
        float4 _Ripples[4];
        CBUFFER_END
        ENDHLSL
        Pass
        {
            Name "ArenaForward"
            Tags { "LightMode"="UniversalForward" }
            ZWrite On Cull Back
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; half3 normalWS : TEXCOORD1; half fog : TEXCOORD2; half3 vertexLight : TEXCOORD3; };
            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionWS=TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS=TransformWorldToHClip(o.positionWS);
                o.normalWS=TransformObjectToWorldNormal(v.normalOS);
                o.fog=ComputeFogFactor(o.positionCS.z);
                o.vertexLight=VertexLighting(o.positionWS,o.normalWS);
                return o;
            }
            float Line(float x,float width)
            {
                float d=abs(frac(x+.5)-.5);
                float aa=max(fwidth(x),.001);
                return 1-smoothstep(width,width+aa,d);
            }
            // Two offset triangular lattices find the nearest hexagonal cell.
            float HexEdge(float2 p)
            {
                const float2 s=float2(1,1.7320508);
                float2 a=p-s*floor(p/s+.5);
                float2 b=p-s*(floor((p-s*.5)/s+.5)+.5);
                float2 h=abs(dot(a,a)<dot(b,b)?a:b);
                float edge=.5-max(h.x,dot(h,float2(.5,.8660254)));
                return 1-smoothstep(.012,.012+max(fwidth(edge),.006),edge);
            }
            float Proximity(float2 p,float4 top)
            {
                float2 d=p-top.xy;
                return top.w*saturate(1-dot(d,d)/1.55);
            }
            half4 Frag(Varyings i):SV_Target
            {
                float2 p=i.positionWS.xz;
                float r=length(p), nr=r/max(_ArenaRadius,.5);
                float angle=atan2(p.y,p.x+1e-6);
                float3 n=NormalizeNormalPerPixel(i.normalWS);
                float2 radial=p/max(r,.05);
                float3 tangent=normalize(float3(-radial.y,.0001,radial.x));
                // Radial brushing + long sparse scratches: attenuate with screen footprint
                // rather than aliasing micro-detail at the high gameplay camera.
                float grainPhase=r*39+sin(angle*19)*.27;
                float grainFade=1-saturate(fwidth(grainPhase)*1.8);
                float brush=sin(grainPhase*6.283185)*grainFade;
                float scratch=Line(r*9.4+sin(angle*37)*.19,.018)*(.35+.65*sin(angle*11+1)*sin(angle*11+1));
                float wear=saturate((.5+.5*brush)*.48+scratch*.32)*_Wear;
                float3 brushedNormal=normalize(n+tangent*brush*_Wear*.075);
                float3 view=GetWorldSpaceNormalizeViewDir(i.positionWS);
                float anisotropy=pow(saturate(1-abs(dot(tangent,view))),7)*.10;
                float pulse=.88+.12*sin(_ArenaClock*1.570796+nr*8);
                float nearTop=max(Proximity(p,_TopA),Proximity(p,_TopB));
                float ripple=0, rimHit=0;
                [unroll] for(int k=0;k<4;k++)
                {
                    float4 hit=_Ripples[k];
                    float fade=hit.w*saturate(1-hit.z/.8);
                    float dist=length(p-hit.xy);
                    float band=abs(dist-hit.z*8.5);
                    ripple+=fade*(1-smoothstep(.035,.15,band));
                    float2 hd=hit.xy/max(length(hit.xy),.05);
                    rimHit+=fade*pow(saturate(dot(radial,hd)),28);
                }
                ripple=saturate(ripple);rimHit=saturate(rimHit);
                float3 albedo=_BaseColor.rgb*(.84+wear*.55+anisotropy);
                float3 emission=0;
                if(_SurfaceMode<.5)
                {
                    float hex=HexEdge(p*1.28);
                    float rings=Line(nr*5.0,.025)*(.22+.78*step(.55,nr));
                    float spokes=Line(angle*3.8197186,.025)*smoothstep(.58,.88,nr);
                    float circuit=saturate(hex*.20+rings*.65+spokes*.5);
                    albedo*=1+.09*hex+.12*rings;
                    emission=_Primary.rgb*(_PatternGain*circuit*(.11+.42*nearTop)*pulse+.48*ripple);
                }
                else if(_SurfaceMode<1.5)
                {
                    float seams=Line(angle*3.8197186,.016)*step(.8,nr);
                    albedo*=1-.17*seams;
                }
                else
                {
                    float flow=.5+.5*sin(angle*12-_ArenaClock*3.141593+sin(r*5)*.7);
                    float lane=pow(flow,5);
                    float3 tint=_SurfaceMode<2.5?_Secondary.rgb:_Primary.rgb;
                    albedo=lerp(albedo,tint*.30,.45);
                    // Preserve solid alloy on the broad bowl wall; concentrate the
                    // HDR flow in narrow inset channels and on the upper shoulder.
                    // Outer venue LED ribbons keep their original full-width flow.
                    float bowlWall=(_SurfaceMode<2.5?1:0)*(1-smoothstep(.28,.75,abs(n.y)))*(1-smoothstep(1.05,1.28,nr));
                    float channel=Line(i.positionWS.y*2.35+.17,.065);
                    float wallMask=.16+.84*channel;
                    float emissionMask=lerp(1,wallMask,bowlWall);
                    albedo*=lerp(1,.72+.28*channel,bowlWall);
                    emission=tint*_RingGain*(.30+.72*lane+.8*rimHit)*emissionMask;
                }
                SurfaceData s=(SurfaceData)0;
                s.albedo=albedo;
                s.metallic=_Metallic;
                s.smoothness=saturate(_Smoothness-wear*.27+anisotropy);
                s.normalTS=half3(0,0,1);s.occlusion=1;s.alpha=1;
                s.emission=emission;
                InputData d=(InputData)0;
                d.positionWS=i.positionWS;d.normalWS=brushedNormal;d.viewDirectionWS=view;
                d.shadowCoord=TransformWorldToShadowCoord(i.positionWS);
                d.bakedGI=SampleSH(brushedNormal);d.vertexLighting=i.vertexLight;
                d.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(i.positionCS);
                d.shadowMask=half4(1,1,1,1);d.fogCoord=i.fog;
                half4 result=UniversalFragmentPBR(d,s);
                result.rgb=MixFog(result.rgb,i.fog);
                return result;
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On ColorMask R Cull Back
            HLSLPROGRAM
            #pragma vertex VertDepth
            #pragma fragment FragDepth
            float4 VertDepth(float4 pos:POSITION):SV_POSITION {return TransformObjectToHClip(pos.xyz);}
            half FragDepth(float4 pos:SV_POSITION):SV_Target {return pos.z;}
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0 Cull Back
            HLSLPROGRAM
            #pragma vertex VertShadow
            #pragma fragment FragShadow
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection, _LightPosition;
            float4 VertShadow(float4 pos:POSITION,float3 normal:NORMAL):SV_POSITION
            {
                float3 p=TransformObjectToWorld(pos.xyz);
                float3 n=TransformObjectToWorldNormal(normal);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                    float3 l=normalize(_LightPosition-p);
                #else
                    float3 l=_LightDirection;
                #endif
                float4 clip=TransformWorldToHClip(ApplyShadowBias(p,n,l));
                #if UNITY_REVERSED_Z
                    clip.z=min(clip.z,clip.w*UNITY_NEAR_CLIP_VALUE);
                #else
                    clip.z=max(clip.z,clip.w*UNITY_NEAR_CLIP_VALUE);
                #endif
                return clip;
            }
            half4 FragShadow():SV_Target {return 0;}
            ENDHLSL
        }
    }
    Fallback Off
}
