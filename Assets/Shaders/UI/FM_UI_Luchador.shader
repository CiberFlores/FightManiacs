// Gradación de los renders de luchador en las pantallas rehechas de Fight Maniacs (original; 2026-12-01). Los renders VS salen de
// Blender con luz neutra de estudio; aquí se integran con un tono NATURAL (petición del usuario 2026-12-01): piel y ropa con su color
// real, un punto más de contraste, un contraluz fino del color de la pantalla en el borde de la silueta (calculado con el alfa del
// propio render) y un fundido a penumbra hacia abajo para que el cuerpo se pierda en el fondo. Compatible con uGUI en URP, máscaras y
// RectMask2D. Sin animación (no depende del tiempo).
Shader "FightManiacs/UI/Luchador"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _Contrast ("Contraste", Range(0.5, 2)) = 1.1
        _Saturation ("Saturación", Range(0, 2)) = 1.1
        _Exposure ("Exposición", Range(0.3, 1.5)) = 1.0
        _Gamma ("Medios tonos (gamma)", Range(0.5, 2)) = 1.16
        _Warm ("Tono de la luz", Color) = (1, 0.97, 0.95, 1)
        _RimColor ("Contraluz", Color) = (1, 0.22, 0.12, 1)
        _RimStrength ("Fuerza del contraluz", Range(0, 3)) = 0.3
        _RimTexels ("Ancho del contraluz (texeles)", Float) = 5
        _FadeColor ("Color del fundido", Color) = (0.03, 0.008, 0.01, 1)
        _FadeStart ("Fundido desde (V)", Range(0, 1)) = 0.2
        _FadeAmount ("Fuerza del fundido", Range(0, 1)) = 0.6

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
            Name "Default"
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP

            struct appdata_t { float4 vertex : POSITION; float4 color : COLOR; float2 texcoord : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f { float4 vertex : SV_POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; float4 worldPosition : TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            fixed4 _Color, _TextureSampleAdd, _RimColor, _FadeColor, _Warm;
            float4 _ClipRect;
            float _Gamma, _Contrast, _Saturation, _Exposure, _RimStrength, _RimTexels, _FadeStart, _FadeAmount;

            v2f vert(appdata_t v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.worldPosition = v.vertex;
                o.vertex = UnityObjectToClipPos(o.worldPosition);
                o.uv = v.texcoord;
                o.color = v.color * _Color;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float2 uv = i.uv;
                half4 tex = tex2D(_MainTex, uv) + _TextureSampleAdd;
                float a = tex.a;
                float3 c = pow(saturate(tex.rgb), _Gamma) * _Exposure * _Warm.rgb; // medios tonos más densos y luz cálida
                float l = dot(c, float3(0.3, 0.59, 0.11));
                c = lerp(l.xxx, c, _Saturation);
                c = saturate((c - 0.5) * _Contrast + 0.5);
                // Contraluz: cuánto falta de alfa alrededor (8 muestras) = cercanía al borde de la silueta.
                float2 d = _MainTex_TexelSize.xy * _RimTexels;
                float around = 0;
                around += tex2D(_MainTex, uv + float2(d.x, 0)).a; around += tex2D(_MainTex, uv - float2(d.x, 0)).a;
                around += tex2D(_MainTex, uv + float2(0, d.y)).a; around += tex2D(_MainTex, uv - float2(0, d.y)).a;
                around += tex2D(_MainTex, uv + d).a; around += tex2D(_MainTex, uv - d).a;
                around += tex2D(_MainTex, uv + float2(d.x, -d.y)).a; around += tex2D(_MainTex, uv + float2(-d.x, d.y)).a;
                float rim = saturate((1.0 - around / 8.0) * 2.2) * a;
                c += _RimColor.rgb * rim * _RimStrength;
                // Fundido hacia abajo (la cadera se pierde en el humo).
                float fade = saturate((_FadeStart - uv.y) / max(0.001, _FadeStart)) * _FadeAmount;
                c = lerp(c, _FadeColor.rgb, fade);
                half4 col = half4(c, a) * i.color;
                #ifdef UNITY_UI_CLIP_RECT
                col.a *= UnityGet2DClipping(i.worldPosition.xy, _ClipRect);
                #endif
                #ifdef UNITY_UI_ALPHACLIP
                clip(col.a - 0.001);
                #endif
                return col;
            }
            ENDCG
        }
    }
}
