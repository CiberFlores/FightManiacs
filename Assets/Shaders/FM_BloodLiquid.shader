// Barra de vida de Fight Maniacs (original): sangre líquida que se mueve de forma fluida.
// _Side 0 / 1: relleno de P1 (de 0 a la frontera) o de P2 (de la frontera a 1). Líquido espeso con remolinos (ruido con dominio
//   deformado), vetas oscuras, burbujas que suben, superficie que se mece con un brillo húmedo y espuma roja cerca de la frontera.
//   Fluye hacia la frontera (empuja contra el rival). El color del Image (color del jugador) tiñe la sangre.
// _Side 2: frente de choque (franja centrada en la frontera): costura ondulada al rojo blanco, espuma y salpicaduras.
// El tiempo lo entrega el script (_FmTime) para congelarlo con la accesibilidad. Compatible con uGUI (URP).
Shader "FightManiacs/UI/BloodLiquid"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _Side ("Lado (0 P1, 1 P2, 2 frente)", Float) = 0
        _Boundary ("Frontera (0..1)", Range(0, 1)) = 0.5
        _Aspect ("Ancho / alto de la barra", Float) = 28
        _FmTime ("Tiempo (script)", Float) = 0
        _Blood ("Sangre (0 apagada, 1 completa)", Range(0, 1)) = 1
        _Danger ("Peligro (poca barra)", Range(0, 1)) = 0
        _Fury ("Furia", Range(0, 1)) = 0
        _Surge ("Oleada (golpe reciente)", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" "CanUseSpriteAtlas"="True" }
        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            Name "Default"
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            struct appdata { float4 vertex : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; };

            sampler2D _MainTex;
            fixed4 _Color;
            float _Side, _Boundary, _Aspect, _FmTime, _Blood, _Danger, _Fury, _Surge;

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color * _Color;
                return o;
            }

            float hash21(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
            float2 hash22(float2 p) { float h = hash21(p); return float2(h, hash21(p + h + 17.17)); }

            float noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(hash21(i), hash21(i + float2(1, 0)), u.x), lerp(hash21(i + float2(0, 1)), hash21(i + float2(1, 1)), u.x), u.y);
            }

            float fbm(float2 p)
            {
                float v = 0.0, a = 0.5;
                for (int k = 0; k < 4; k++) { v += a * noise(p); p = p * 2.03 + float2(1.7, 9.2); a *= 0.5; }
                return v;
            }

            fixed4 liquid(v2f i)
            {
                float2 uv = i.uv;
                float t = _FmTime;
                float dir = _Side < 0.5 ? 1.0 : -1.0;            // fluye hacia la frontera
                float2 p = float2(uv.x * _Aspect, uv.y);
                float speed = 1.0 + 1.6 * _Surge + 0.8 * _Fury;

                // Remolinos: ruido con el dominio deformado por otro ruido que también se desplaza.
                float2 q = float2(fbm(p * 0.55 + float2(-t * 0.7 * dir * speed, t * 0.12)),
                                  fbm(p * 0.55 + float2(5.2, 1.3) + float2(t * 0.2, -t * 0.35)));
                float n = fbm(p * 0.9 + 2.4 * q + float2(-t * 1.1 * dir * speed, 0.0));

                // Profundidad: oscuro abajo, más vivo arriba.
                float depth = lerp(0.38, 1.0, smoothstep(0.0, 0.9, uv.y));

                // Superficie que se mece y brillo húmedo justo bajo ella.
                float surf = 0.86 + 0.05 * sin(uv.x * _Aspect * 0.8 - t * 2.6 * dir) + 0.035 * sin(uv.x * _Aspect * 2.1 + t * 1.7) + 0.05 * (n - 0.5);
                float shine = smoothstep(surf - 0.16, surf - 0.02, uv.y) * (1.0 - smoothstep(surf - 0.02, surf + 0.05, uv.y));
                float above = smoothstep(surf - 0.01, surf + 0.04, uv.y);   // por encima de la superficie: menisco más oscuro

                // Vetas: hilos oscuros de sangre coagulada que viajan con el líquido.
                float vein = 1.0 - saturate(abs(n - 0.5) * 10.0);

                float3 player = i.color.rgb;
                float3 blood = float3(0.55, 0.0, 0.02);
                float3 deep = float3(0.05, 0.0, 0.008);
                float3 tint = lerp(blood, player, 0.42);
                float m = smoothstep(0.22, 0.85, n);
                float3 col = lerp(deep, tint * 1.35, m) * depth;
                // Corrientes: hilos alargados en la dirección del flujo (se nota que el líquido corre).
                float stream = noise(float2(uv.x * _Aspect * 0.35 - t * 1.6 * dir * speed, uv.y * 9.0 + q.x * 2.0));
                col += tint * 0.22 * smoothstep(0.62, 0.9, stream);
                col = lerp(col, deep * 0.6, vein * (0.3 + 0.35 * _Blood));
                col = lerp(col, col * 0.5, above);
                col += shine * lerp(tint, float3(1.0, 0.8, 0.8), 0.7) * (0.75 + 0.35 * _Fury);

                // Burbujas que suben y viajan.
                float2 bp = float2(uv.x * _Aspect * 1.4 + t * 0.5 * dir * speed, uv.y * 1.4 - t * 0.9);
                float2 cell = floor(bp), f = frac(bp) - 0.5;
                float h = hash21(cell);
                float r = 0.07 + 0.09 * h;
                float2 off = (hash22(cell) - 0.5) * 0.5;
                float d = length(f - off);
                float bub = step(0.84, h) * (smoothstep(r, r * 0.55, d) - smoothstep(r * 0.55, r * 0.2, d) * 0.6);
                col += bub * 0.25 * lerp(tint, float3(1, 0.85, 0.85), 0.5);

                // Espuma roja cerca de la frontera (el líquido choca con el del rival).
                float dB = abs(uv.x - _Boundary) * _Aspect;          // en altos de barra
                float froth = exp(-dB * 2.2) * (0.55 + 0.45 * n);
                col = lerp(col, float3(1.0, 0.18, 0.12), saturate(froth * (0.35 + 0.35 * _Blood)));

                // Peligro: el lado que va perdiendo late.
                col *= 1.0 + _Danger * (0.25 + 0.25 * sin(t * 9.0));

                fixed4 tex = tex2D(_MainTex, uv);
                col *= lerp(0.88, 1.08, tex.r);                      // vetas finas del sprite
                return fixed4(col, i.color.a * tex.a);
            }

            fixed4 front(v2f i)
            {
                float2 uv = i.uv;
                float t = _FmTime;
                // Costura ondulada: la frontera nunca es una línea recta.
                float wave = 0.5 + 0.13 * sin(uv.y * 9.0 + t * 6.5) + 0.07 * sin(uv.y * 23.0 - t * 11.0) + 0.12 * (fbm(float2(uv.y * 3.0, t * 1.8)) - 0.5);
                float dx = abs(uv.x - wave);
                float core = exp(-dx * 38.0);
                float halo = exp(-dx * 9.0) * 0.55;
                // Espuma y salpicaduras alrededor de la costura.
                float2 sp = float2(uv.x * 7.0, uv.y * 3.0 + t * 2.5);
                float spl = step(0.8, noise(sp * 2.7 + t)) * exp(-dx * 6.0);
                float a = saturate(max(max(core, halo), spl * 0.9)) * (0.85 + 0.15 * _Blood);
                float3 hot = lerp(float3(1.0, 0.1, 0.06), float3(1.6, 1.25, 1.1), core);   // al rojo blanco en el centro (HDR para el bloom)
                hot *= 1.0 + 0.6 * _Surge;
                return fixed4(hot, a * i.color.a);
            }

            fixed4 frag(v2f i) : SV_Target
            {
                return _Side > 1.5 ? front(i) : liquid(i);
            }
            ENDCG
        }
    }
}
