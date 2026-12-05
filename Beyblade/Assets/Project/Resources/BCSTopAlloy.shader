Shader "BeybladeCombat/Top Alloy"
{
    Properties
    {
        _BaseColor ("Authored color", Color) = (1,1,1,1)
        _BaseMap ("Authored albedo", 2D) = "white" {}
        [HDR] _SourceEmission ("Authored emission", Color) = (0,0,0,1)
        _TeamColor ("Team edge", Color) = (.16,.78,1,1)
        _Metallic ("Metallic", Range(0,1)) = .6
        _Smoothness ("Smoothness", Range(0,1)) = .7
        _AccentGain ("Accent gain", Range(0,3)) = 1.6
        _RimGain ("Rim gain", Range(0,2)) = .75
        _CoreGain ("Core gain", Range(0,1)) = .35
        _PartKind ("Blade / Ratchet / Tip", Float) = 0
        [HideInInspector] _PartBounds ("Part center, min Y, center Z, inverse radius", Vector) = (0,0,0,1)
        [HideInInspector] _InvPartHeight ("Inverse height", Float) = 1
        [HideInInspector] _SpinResponse ("RPM, fatigue, pulse", Vector) = (0,0,1,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
        float4 _BaseColor, _BaseMap_ST, _SourceEmission, _TeamColor, _PartBounds, _SpinResponse;
        float4x4 _MeshToPart;
        float _Metallic, _Smoothness, _AccentGain, _RimGain, _CoreGain, _PartKind, _InvPartHeight;
        CBUFFER_END
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        ENDHLSL
        Pass
        {
            Name "TopForward"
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
            struct Attributes { float4 positionOS:POSITION; float3 normalOS:NORMAL; float2 uv:TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS:SV_POSITION;
                float3 positionWS:TEXCOORD0;
                half3 normalWS:TEXCOORD1;
                float3 part:TEXCOORD2;
                float2 uv:TEXCOORD3;
                half fog:TEXCOORD4;
                half3 vertexLight:TEXCOORD5;
            };
            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionWS=TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS=TransformWorldToHClip(o.positionWS);
                o.normalWS=TransformObjectToWorldNormal(v.normalOS);
                float3 p=mul(_MeshToPart,float4(v.positionOS.xyz,1)).xyz-_PartBounds.xyz;
                o.part=float3(p.x*_PartBounds.w,p.y*_InvPartHeight,p.z*_PartBounds.w);
                o.uv=TRANSFORM_TEX(v.uv,_BaseMap);
                o.fog=ComputeFogFactor(o.positionCS.z);
                o.vertexLight=VertexLighting(o.positionWS,o.normalWS);
                return o;
            }
            // Anti-alias narrow inlaid channels and taper unresolved accents rather
            // than letting them shimmer or cover the small top at gameplay distance.
            float Band(float value,float center,float width)
            {
                float aa=max(fwidth(value),.001);
                return (1-smoothstep(width,width+aa,abs(value-center)))*saturate(2*width/aa);
            }
            half4 Frag(Varyings i):SV_Target
            {
                float3 n=NormalizeNormalPerPixel(i.normalWS);
                float3 view=GetWorldSpaceNormalizeViewDir(i.positionWS);
                float r=length(i.part.xz);
                float h=saturate(i.part.y);
                float spin=saturate(_SpinResponse.x), fatigue=saturate(_SpinResponse.y);
                float rim=pow(1-saturate(dot(n,view)),3.5);
                // Concentric blade inlays, a ratchet side stripe, and a thin tip collar.
                float blade=max(Band(r,.52,.025)*smoothstep(.45,.8,h),Band(h,.58,.025)*smoothstep(.60,.85,r));
                float ratchet=Band(h,.64,.045)*smoothstep(.45,.8,r);
                float tip=Band(h,.78,.045)*smoothstep(.28,.65,r);
                float accent=_PartKind<.5?blade:_PartKind<1.5?ratchet:tip;
                float core=(1-smoothstep(.12,.44,r))*smoothstep(.68,.96,h)*(_PartKind<.5?1:0);
                float3 team=_TeamColor.rgb;
                float3 hot=lerp(team,float3(1,.07,.035),fatigue*.78);
                float3 albedo=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv).rgb*_BaseColor.rgb;
                // Preserve the original palette on all broad surfaces. Only narrow
                // channels and the soft Fresnel contour contribute additional HDR light.
                float3 emission=_SourceEmission.rgb+
                    hot*(accent*_AccentGain*(.23+.77*spin)*_SpinResponse.z+
                         core*_CoreGain*spin)+
                    team*_RimGain*rim*(.45+.55*spin);
                SurfaceData s=(SurfaceData)0;
                s.albedo=albedo; s.metallic=_Metallic; s.smoothness=_Smoothness;
                s.normalTS=half3(0,0,1); s.occlusion=1; s.alpha=1; s.emission=emission;
                InputData d=(InputData)0;
                d.positionWS=i.positionWS; d.normalWS=n; d.viewDirectionWS=view;
                d.shadowCoord=TransformWorldToShadowCoord(i.positionWS);
                d.bakedGI=SampleSH(n); d.vertexLighting=i.vertexLight;
                d.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(i.positionCS);
                d.shadowMask=half4(1,1,1,1); d.fogCoord=i.fog;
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
