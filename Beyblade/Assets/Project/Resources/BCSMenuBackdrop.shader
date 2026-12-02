Shader "BeybladeCombat/UI/Menu Backdrop"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _Decorate ("Decoration", Float) = 1
        _Motion ("Motion", Float) = 1
        _HighContrast ("High Contrast", Float) = 0
        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
        [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip ("Use Alpha Clip", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" "CanUseSpriteAtlas"="True" }
        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }
        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            Name "MenuBackdrop"
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"
            struct appdata
            {
                float4 vertex : POSITION;
                fixed4 color : COLOR;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct v2f
            {
                float4 vertex : SV_POSITION;
                fixed4 color : COLOR;
                float2 uv : TEXCOORD0;
                float4 local : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            sampler2D _MainTex;
            fixed4 _Color, _TextureSampleAdd;
            float4 _ClipRect;
            float _Decorate, _Motion, _HighContrast;
            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.local = v.vertex;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.color = v.color * _Color;
                o.uv = v.uv;
                return o;
            }
            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 baseColor = (tex2D(_MainTex, i.uv) + _TextureSampleAdd) * i.color;
                // Never replace the original Image opacity: transparent result layouts and
                // inspection remain transparent. High contrast is the original plain tint.
                float gain = saturate(_Decorate) * (1.0 - saturate(_HighContrast));
                if (gain > .001)
                {
                    float2 p = i.uv;
                    float aspect = clamp(_ScreenParams.x / max(1.0,_ScreenParams.y), .6, 3.5);
                    float2 q = float2(p.x * aspect, p.y);
                    float2 c = q - float2(.14 * aspect,.82);
                    float2 w = q - float2(.88 * aspect,.20);
                    float cool = exp(-dot(c,c) * 4.0);
                    float warm = exp(-dot(w,w) * 6.5);
                    // Analytic anti-aliased grid in aspect-correct normalized coordinates.
                    float2 cell = q * 13.0;
                    float2 d = abs(frac(cell + .5) - .5);
                    float2 aa = max(fwidth(cell),float2(.006,.006));
                    float2 gridLine = 1.0 - smoothstep(float2(.012,.012),float2(.012,.012) + aa,d);
                    float grid = max(gridLine.x,gridLine.y) * (.4 + .6 * cool);
                    float phase = _Time.y * .035 * saturate(_Motion);
                    float sweep = 1.0 - smoothstep(.015,.085,abs(frac(q.x * .48 + q.y * .24 - phase) - .38));
                    float edges = saturate(abs(p.x - .5) * 2.3);
                    float3 decor = float3(.012,.042,.075) * cool + float3(.050,.024,.010) * warm
                        + float3(.012,.040,.052) * grid * edges
                        + float3(.010,.032,.044) * sweep * edges;
                    baseColor.rgb = saturate(baseColor.rgb + decor * gain);
                }
                #ifdef UNITY_UI_CLIP_RECT
                    baseColor.a *= UnityGet2DClipping(i.local.xy, _ClipRect);
                #endif
                #ifdef UNITY_UI_ALPHACLIP
                    clip(baseColor.a - .001);
                #endif
                return baseColor;
            }
            ENDCG
        }
    }
}
