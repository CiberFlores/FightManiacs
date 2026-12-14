// Relleno líquido de las barras del HUD de combate de Fight Maniacs (original; 2026-11-30, segunda versión: «lava»).
// Material oscuro y denso (costra) atravesado por vetas encendidas que avanzan hacia la unión central (_Flow), se ensanchan y vuelven a cerrarse,
// también con los luchadores quietos. Volumen vertical (sombra abajo, reflejo apagado arriba) y una costura tenue en el borde.
// Al recibir un golpe, una onda breve (_WaveAt, _WaveAmp: la lanza Feel) recorre el relleno ensanchando y encendiendo las vetas a su
// paso, y el material vuelve al flujo lento. Tres colores por material: oscuro (costra), medio (veta) y caliente (núcleo de la veta).
// El tiempo lo entrega el script (_FmTime) para frenarlo o congelarlo con la accesibilidad del HUD. Compatible con uGUI en URP,
// máscaras (stencil), RectMask2D e Image «Filled» (las UV de un sprite blanco recorren la barra de 0 a 1).
Shader "FightManiacs/UI/HudEnergy"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _ColDark ("Color de la costra", Color) = (0.035, 0.0, 0.07, 1)
        _ColMid ("Color de la veta", Color) = (0.42, 0.06, 0.78, 1)
        _ColHot ("Color del núcleo", Color) = (0.75, 0.45, 1, 1)
        _FmTime ("Tiempo (script)", Float) = 0
        _Aspect ("Ancho / alto de la imagen", Float) = 10
        _Dir ("Sentido del flujo (+1 derecha, -1 izquierda)", Float) = 1
        _Flow ("Avance de las vetas (altos de barra por segundo)", Float) = 0.5
        _EdgeAt ("Borde que avanza (U)", Float) = 1
        _WaveAt ("Frente de la onda (U)", Float) = -10
        _WaveAmp ("Fuerza de la onda", Range(0, 2)) = 0
        _Surge ("Oleada (golpe reciente)", Range(0, 1)) = 0
        _Fury ("Furia", Range(0, 1)) = 0
        _Danger ("Peligro (poca barra)", Range(0, 1)) = 0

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
            fixed4 _Color, _TextureSampleAdd, _ColDark, _ColMid, _ColHot;
            float4 _ClipRect;
            float _FmTime, _Aspect, _Dir, _Flow, _EdgeAt, _WaveAt, _WaveAmp, _Surge, _Fury, _Danger;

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
                float t = _FmTime;
                // Espacio en «altos de barra»: el dibujo no se estira con la longitud de la barra.
                float2 p = float2(uv.x * _Aspect, uv.y);

                // Onda del golpe: banda que recorre el relleno (en altos de barra), con una estela suave detrás.
                float dw = (uv.x - _WaveAt) * _Aspect;
                float wave = _WaveAmp * (exp(-dw * dw * 0.9) + 0.35 * exp(-dw * dw * 0.12));

                // Lava: todo el dibujo viaja hacia la unión central a _Flow altos de barra por segundo (también con los luchadores
                // quietos) y, dentro de ese marco que avanza, el ruido se deforma con el tiempo: cada veta cambia de forma mientras pasa.
                float2 pa = float2(p.x - t * _Flow * _Dir, p.y);
                float2 q = pa * float2(0.85, 1.7);
                q.y += wave * 0.35 * sin(dw * 2.4);                                  // la onda empuja la masa
                float2 w = float2(fbm(q * 0.7 + float2(0.0, t * 0.05)), fbm(q * 0.7 + float2(5.2, -t * 0.04)));
                float mass = fbm(q + w * 1.4 + float2(0.0, t * 0.02));

                // Vetas: crestas de un ruido deformado; su umbral «respira» (se ensanchan y se cierran) y la onda las abre.
                float ridge = 1.0 - abs(fbm(q * 1.5 + w * 0.9 + float2(0.0, t * 0.035)) * 2.0 - 1.0);
                float breathe = 0.5 + 0.5 * sin(t * 0.6 + mass * 6.0 + pa.x * 0.55);       // por zonas, no toda la barra a la vez
                float thr = lerp(0.925, 0.872, breathe) - wave * 0.13 - _Fury * 0.04;
                float vein = smoothstep(thr, thr + 0.045, ridge);
                float core = smoothstep(thr + 0.045, thr + 0.09, ridge);
                float haze = smoothstep(thr - 0.14, thr, ridge);

                // Costra densa y oscura, con algo de relieve.
                float crust = 0.45 + 0.55 * smoothstep(0.25, 0.8, mass);
                float3 col = _ColDark.rgb * crust;
                col += _ColMid.rgb * haze * 0.10;                                    // calor bajo la costra junto a las vetas
                col = lerp(col, _ColMid.rgb, vein * 0.85);
                col += _ColHot.rgb * core * (0.5 + 0.4 * saturate(wave) + 0.3 * _Fury);
                col += _ColMid.rgb * wave * 0.22;                                    // la onda se ve como un pulso de calor

                // Volumen: sombra abajo, reflejo apagado arriba.
                col *= 0.55 + 0.45 * smoothstep(0.0, 0.6, uv.y);
                col += _ColMid.rgb * 0.05 * smoothstep(0.82, 0.96, uv.y) * (1.0 - smoothstep(0.96, 1.0, uv.y));

                // Costura tenue en el borde que avanza (el nivel real de la barra).
                float d = abs(uv.x - _EdgeAt) * _Aspect;
                col += _ColMid.rgb * exp(-d * d * 28.0) * (0.22 + 0.25 * _Surge);

                // Peligro (poca barra): la costra late despacio.
                col *= 1.0 - _Danger * 0.2 * (0.5 + 0.5 * sin(t * 3.0));

                half4 c = half4(col, 1.0) * i.color;
                c.a *= (tex2D(_MainTex, uv) + _TextureSampleAdd).a;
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
