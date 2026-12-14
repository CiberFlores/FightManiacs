// Fight Maniacs · sangre cinematográfica para interfaces y cinemáticas (uGUI, original; rehecha el 2026-11-22: «llamativa pero
// no excesiva»). Se dibuja sobre un RawImage a pantalla completa:
// - Goterones aislados (_Drip = largo, _Density = cuántas columnas tienen uno): nacen en una gota del borde de arriba, bajan
//   despacio estrechándose, acaban en una gota gruesa y de vez en cuando sueltan una gotita.
// - Una salpicadura realista en la esquina de arriba a la derecha (_Splats): mancha deformada, latigazos y gotas satélite.
// - Salpicones en la «lente» (_Lens, solo cinemática) con la misma forma, y una pincelada de sangre horizontal tras un título
//   (_Smear = cuánto se ha pintado, de izquierda a derecha; _SmearY = altura del centro, 0..1).
// - Viñeta oscura de cine (_Edge): no es sangre sólida, solo oscurece los bordes con un rojo muy profundo.
// - Charco desde abajo (_Pool), por compatibilidad (las pantallas nuevas no lo usan).
// Relieve húmedo con su brillo; _Amount multiplica todo (opción de sangre); el tiempo lo da el script (_FmTime).
Shader "FightManiacs/UI/BloodScreen"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _Amount ("Cantidad (opción de sangre)", Range(0, 1)) = 1
        _Drip ("Largo de los goterones", Range(0, 1)) = 0.2
        _Density ("Columnas con goterón", Range(0, 1)) = 0.16
        _Edge ("Viñeta", Range(0, 1)) = 0.4
        _Splats ("Salpicadura de la esquina", Range(0, 1)) = 0.5
        _Lens ("Salpicones en la lente", Range(0, 1)) = 0
        _Pool ("Charco desde abajo", Range(0, 1)) = 0
        _Smear ("Pincelada (avance)", Range(0, 1)) = 0
        _SmearY ("Pincelada (altura)", Range(0, 1)) = 0.54
        _Wet ("Humedad", Range(0, 1)) = 1
        _Low ("(sin uso)", Range(0, 1)) = 0
        _Aspect ("Ancho / alto", Float) = 1.7778
        _FmTime ("Tiempo (script)", Float) = 0
        _Seed ("Semilla", Float) = 0
        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" "CanUseSpriteAtlas"="True" }
        Stencil { Ref [_Stencil] Comp [_StencilComp] Pass [_StencilOp] ReadMask [_StencilReadMask] WriteMask [_StencilWriteMask] }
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

            struct appdata { float4 vertex : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; };

            sampler2D _MainTex;
            fixed4 _Color;
            float _Amount, _Drip, _Density, _Edge, _Splats, _Lens, _Pool, _Smear, _SmearY, _Wet, _Low, _Aspect, _FmTime, _Seed;

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color * _Color;
                return o;
            }

            float hash(float n) { return frac(sin(n * 12.9898 + _Seed * 78.233) * 43758.5453); }
            float hash21(float2 p) { p = frac(p * float2(123.34, 456.21) + _Seed * 0.137); p += dot(p, p + 45.32); return frac(p.x * p.y); }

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

            // Salpicadura orgánica centrada en c (espacio p: x en altos de pantalla), radio rad, que crece con grow (0..1).
            // dirBias inclina los latigazos y satélites hacia una dirección (0 = sin preferencia).
            float Splat(float2 p, float2 c, float rad, float s, float grow, float2 dirBias)
            {
                float2 q = p - c;
                float dist = length(q);
                float ang = atan2(q.y, q.x);
                float2 cs = float2(cos(ang), sin(ang));
                float bias = saturate(dot(cs, dirBias)) ;
                float wob = noise(cs * 2.2 + s * 7.3) * 0.45 + noise(cs * 5.5 + s * 3.1) * 0.2;
                float lash = pow(noise(cs * 1.6 + s * 4.9), 6.0) * rad * (2.4 + 2.5 * bias) * grow;
                float edge = rad * (0.7 + wob) * (0.4 + 0.6 * grow) + lash;
                float h = smoothstep(edge, edge - 0.004, dist) * (1.0 + 0.4 * saturate(1.0 - dist / max(0.001, rad)));
                for (int g = 0; g < 7; g++)
                {
                    float ga = hash(s * 11.0 + g * 1.9) * 6.2832;
                    float2 gd2 = float2(cos(ga), sin(ga));
                    gd2 = normalize(lerp(gd2, dirBias, 0.55 * length(dirBias)));
                    float gd = rad * (1.3 + 2.0 * hash(s * 3.0 + g * 7.7)) * grow;
                    float gr = rad * (0.06 + 0.12 * hash(s + g * 2.2)) * (1.0 - 0.3 * hash(s + g));
                    float2 o = q - gd2 * gd;
                    float along = dot(o, gd2), across = dot(o, float2(-gd2.y, gd2.x));
                    float st = along < 0.0 ? 2.2 : 1.0;                         // cola hacia el centro
                    h = max(h, smoothstep(gr, gr * 0.5, length(float2(along / st, across))));
                }
                return h;
            }

            float Thickness(float2 uv)
            {
                float t = _FmTime;
                float2 p = float2(uv.x * _Aspect, uv.y);
                float h = 0.0;

                // Goterones aislados.
                if (_Drip > 0.001 && _Density > 0.001)
                {
                    float cells = 30.0;
                    float x = p.x * cells / _Aspect;
                    for (int k = -1; k <= 1; k++)
                    {
                        float ci = floor(x) + k;
                        float r = hash(ci), r2 = hash(ci + 31.7), r3 = hash(ci + 77.1);
                        if (r > _Density) continue;
                        float rr = r / max(0.001, _Density);                       // 0..1 dentro de los que tienen goterón
                        float cx = ci + 0.5 + (r2 - 0.5) * 0.4;
                        float grow = 0.85 + 0.15 * sin(t * (0.2 + 0.25 * r3) + r * 6.28);
                        float len = _Drip * (0.35 + 0.65 * rr) * grow;
                        float d = 1.0 - uv.y;
                        float k01 = saturate(d / max(0.001, len));
                        float w = (0.16 + 0.16 * r3) * (1.0 - 0.6 * k01);
                        float sway = sin(d * 14.0 + r * 9.0) * 0.05;
                        float dx = abs(x - cx - sway);
                        float stream = (d < len) ? smoothstep(w, w * 0.45, dx) : 0.0;
                        float2 tip = float2((x - cx - sway) / cells * _Aspect, d - len);
                        float bw = w * 1.5 / cells * _Aspect;
                        float bulb = smoothstep(bw, bw * 0.45, length(tip * float2(1.0, 0.8)));
                        // Gota de arriba de la que nace el goterón.
                        float2 top = float2((x - cx) / cells * _Aspect, d);
                        float bead = smoothstep(0.022, 0.012, length(top * float2(0.8, 1.6)));
                        float fall = frac(t * (0.12 + 0.18 * r2) + r3);
                        float dropY = len + fall * (1.0 - len) * 1.3;
                        float2 dp = float2((x - cx) / cells * _Aspect, (d - dropY) * 0.6);
                        float droplet = (fall < 0.8) ? smoothstep(0.0055, 0.002, length(dp)) * step(r2, 0.4) : 0.0;
                        h = max(h, max(max(stream, bulb), max(bead, droplet)));
                    }
                }

                // Salpicadura de la esquina de arriba a la derecha (realista: latigazos y satélites hacia el centro).
                if (_Splats > 0.001)
                {
                    float2 c0 = float2(_Aspect - 0.025, 0.975);                         // pegada a la esquina: no pisa paneles
                    h = max(h, Splat(p, c0, 0.06 * _Splats + 0.018, 3.0, saturate(_Splats * 1.5), normalize(float2(-1.0, -0.55))));
                    // Unas motas sueltas más lejos.
                    float2 g = floor(p * 40.0);
                    float2 f = frac(p * 40.0) - 0.5;
                    float near = smoothstep(0.45 * _Splats + 0.05, 0.08, length(p - c0));
                    h = max(h, step(0.93, hash21(g + 5.0)) * near * smoothstep(0.3, 0.15, length(f)));
                }

                // Salpicones en la lente (solo la cinemática).
                if (_Lens > 0.001)
                {
                    for (int s = 0; s < 5; s++)
                    {
                        float grow = saturate((_Lens - s / 5.0) * 5.0);
                        if (grow <= 0.0) continue;
                        float side = hash(s * 2.3 + 4.0) < 0.5 ? 0.06 + 0.22 * hash(s * 5.1 + 1.0) : 0.72 + 0.22 * hash(s * 5.1 + 1.0);
                        float2 c0 = float2(side * _Aspect, 0.3 + 0.6 * hash(s * 7.3 + 2.0));
                        float rad = 0.028 + 0.045 * hash(s * 3.7);
                        float hs = Splat(p, c0, rad, s + 1.0, grow, float2(0, 0));
                        float2 q = p - c0;
                        float runLen = rad * (1.4 + 2.6 * hash(s + 9.0)) * grow * (0.6 + 0.4 * saturate(t * 0.15));
                        float run = (q.y < 0.0 && -q.y < runLen) ? smoothstep(rad * 0.15, rad * 0.05, abs(q.x + sin(q.y * 40.0) * 0.003)) : 0.0;
                        h = max(h, max(hs, run));
                    }
                }

                // Pincelada horizontal tras el título: borde rasgado, cerdas y huecos de pincel seco al final.
                if (_Smear > 0.001)
                {
                    float x01 = (uv.x - 0.12) / 0.76;                                  // del 12 % al 88 % del ancho
                    float head = _Smear * 1.15 - 0.05;
                    if (x01 > 0.0 && x01 < head)
                    {
                        float body = 0.048 + 0.01 * sin(x01 * 9.0 + 1.3) + 0.016 * fbm(float2(x01 * 6.0, 2.0));
                        float taper = smoothstep(0.0, 0.08, x01) * smoothstep(head, head - 0.12, x01);
                        float dy = abs(uv.y - _SmearY - 0.01 * sin(x01 * 5.0));
                        float rag = (fbm(float2(x01 * 40.0, uv.y * 8.0)) - 0.5) * 0.025;
                        float band = smoothstep(body * taper + rag, body * taper + rag - 0.006, dy);
                        float bristle = noise(float2(x01 * 3.0, uv.y * 140.0));
                        float dry = smoothstep(0.65, 1.0, x01 / max(0.001, head)) * smoothstep(0.35, 0.75, bristle);
                        h = max(h, band * (1.0 - dry * 0.9) * (0.85 + 0.3 * bristle));
                    }
                }

                // Charco (compatibilidad).
                if (_Pool > 0.001)
                {
                    float surf = _Pool + 0.012 * sin(p.x * 9.0 + t * 1.6) + 0.008 * sin(p.x * 23.0 - t * 2.3);
                    h = max(h, smoothstep(surf + 0.004, surf - 0.004, uv.y) * 1.3);
                }
                return h;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                // Viñeta de cine: rojo muy profundo que oscurece los bordes (no es sangre sólida).
                float2 e = min(i.uv, 1.0 - i.uv);
                float edge = min(e.x * _Aspect, e.y);
                float vig = smoothstep(0.32, 0.0, edge) * _Edge * (0.8 + 0.2 * fbm(float2(i.uv.x * _Aspect, i.uv.y) * 4.0));
                fixed4 under = fixed4(0.06, 0.0, 0.008, saturate(vig * 0.6));

                float h = Thickness(i.uv);
                float a = saturate(h * 1.6) * lerp(0.86, 0.98, saturate(h - 0.6));
                if (a < 0.003) return fixed4(under.rgb, under.a * _Amount) * i.color;

                float2 o = float2(-0.0012 / _Aspect, 0.0017);
                float hl = Thickness(i.uv + o), hs = Thickness(i.uv - o * 1.6);
                float lit = saturate((h - hl) * 2.2), shade = saturate((h - hs) * 1.6);
                float mott = fbm(float2(i.uv.x * _Aspect, i.uv.y) * 7.0 + _FmTime * 0.02);
                float3 fresh = float3(0.30, 0.0, 0.012), dark = float3(0.055, 0.0, 0.004);
                float3 col = lerp(fresh, dark, saturate(0.2 + mott * 0.75 + saturate(h - 1.0) * 0.6 + (1.0 - _Wet) * 0.3));
                col *= 1.0 - shade * 0.7;
                col += pow(lit, 2.0) * (0.1 + 0.42 * _Wet) * float3(1.0, 0.6, 0.55);
                col += pow(saturate(mott - 0.55) * 2.2, 3.0) * 0.1 * _Wet * float3(1.0, 0.4, 0.4);
                // La sangre sobre la viñeta.
                float outA = a + under.a * (1.0 - a);
                float3 outC = (col * a + under.rgb * under.a * (1.0 - a)) / max(outA, 0.0001);
                return fixed4(outC, outA * _Amount) * i.color;
            }
            ENDCG
        }
    }
}
