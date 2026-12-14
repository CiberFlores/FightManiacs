// Silueta espectral del Modo Fantasma de Fight Maniacs (original; 2026-11-30): el render del luchador convertido en un eco violeta
// translúcido. La luminancia del render da el volumen (lo claro, más visible), el borde del alfa enciende un contorno violeta y un flujo
// lento de humo (dos capas de ruido que suben) recorre el interior. El tiempo lo entrega el script (_FmTime) para frenarlo o pararlo
// con la accesibilidad («Animación» en Opciones); _Pulse lo sube un instante al cambiar de fantasma. Compatible con uGUI en URP,
// máscaras (stencil) y RectMask2D. Arte propio: no copia la imagen de referencia del usuario.
Shader "FightManiacs/UI/Espectro"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _Deep ("Violeta profundo", Color) = (0.10, 0.02, 0.30, 1)
        _Light ("Violeta claro", Color) = (0.78, 0.58, 1.0, 1)
        _Rim ("Contorno", Color) = (0.72, 0.38, 1.0, 1)
        _FmTime ("Tiempo (script)", Float) = 0
        _Flow ("Velocidad del humo", Float) = 0.12
        _Opacity ("Opacidad del cuerpo", Range(0, 1)) = 0.5
        _Pulse ("Pulso (cambio de fantasma)", Range(0, 1)) = 0
        _EdgePx ("Grosor del contorno (texeles)", Float) = 3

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
            fixed4 _Color, _TextureSampleAdd, _Deep, _Light, _Rim;
            float4 _ClipRect;
            float _FmTime, _Flow, _Opacity, _Pulse, _EdgePx;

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

            float hash21(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
            float vnoise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                float a = hash21(i), b = hash21(i + float2(1, 0)), c = hash21(i + float2(0, 1)), d = hash21(i + float2(1, 1));
                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }
            float fbm(float2 p)
            {
                float s = 0.0, a = 0.5;
                for (int k = 0; k < 4; k++) { s += a * vnoise(p); p = p * 2.03 + float2(17.1, 9.2); a *= 0.5; }
                return s;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float2 uv = i.uv;
                half4 tex = tex2D(_MainTex, uv) + _TextureSampleAdd;
                float a = tex.a;
                float lum = dot(tex.rgb, float3(0.3, 0.59, 0.11));
                // Contorno: diferencia del alfa alrededor (el borde de la silueta y de los huecos entre brazos).
                float2 d = _MainTex_TexelSize.xy * _EdgePx;
                float ax = tex2D(_MainTex, uv + float2(d.x, 0)).a - tex2D(_MainTex, uv - float2(d.x, 0)).a;
                float ay = tex2D(_MainTex, uv + float2(0, d.y)).a - tex2D(_MainTex, uv - float2(0, d.y)).a;
                float edge = saturate(length(float2(ax, ay)) * 1.2);
                // Líneas interiores (músculos, pliegues, pelo): cambios de luminancia del render.
                float2 e = _MainTex_TexelSize.xy * 1.5;
                float lx = dot(tex2D(_MainTex, uv + float2(e.x, 0)).rgb - tex2D(_MainTex, uv - float2(e.x, 0)).rgb, float3(0.3, 0.59, 0.11));
                float ly = dot(tex2D(_MainTex, uv + float2(0, e.y)).rgb - tex2D(_MainTex, uv - float2(0, e.y)).rgb, float3(0.3, 0.59, 0.11));
                float detail = saturate(length(float2(lx, ly)) * 5.0) * a;
                // Humo que sube despacio dentro de la silueta.
                float t = _FmTime * _Flow;
                float n1 = fbm(uv * float2(5.0, 7.0) + float2(0.0, -t));
                float n2 = fbm(uv * float2(11.0, 6.0) + float2(t * 0.7, -t * 1.6) + 3.1);
                float smoke = saturate(n1 * 0.75 + n2 * 0.55 - 0.25);
                float body = saturate(lum * 1.1 + smoke * 0.5);
                float3 col = lerp(_Deep.rgb, _Light.rgb, body);
                col += _Rim.rgb * (edge * 1.6 + detail * 0.9 + _Pulse * 0.35);
                float alpha = a * (_Opacity * (0.30 + 0.55 * body) + smoke * 0.16) + (edge * 0.85 + detail * 0.55) * a;
                alpha = saturate(alpha * (1.0 + _Pulse * 0.4));
                half4 c = half4(col, alpha) * i.color;
                #ifdef UNITY_UI_CLIP_RECT
                c.a *= UnityGet2DClipping(i.worldPosition.xy, _ClipRect);
                #endif
                #ifdef UNITY_UI_ALPHACLIP
                clip(c.a - 0.001);
                #endif
                return c;
            }
            ENDCG
        }
    }
}
