// Fondo cinematográfico de las pantallas de carga y VS de Fight Maniacs (original).
// Sin texturas: grafito oscuro, humo estilizado (ruido de dos octavas), halo carmesí que respira, líneas de energía diagonales,
// destellos de metal y viñeta. Todo se controla por parámetros; el tiempo lo entrega el script (_FmTime) para poder congelarlo
// con las opciones de accesibilidad. Compatible con uGUI (URP) y con coste bajo: 3 evaluaciones de ruido por píxel.
Shader "FightManiacs/UI/CinematicBackground"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _Base ("Base (grafito)", Color) = (0.018, 0.019, 0.026, 1)
        _Smoke ("Humo", Color) = (0.11, 0.115, 0.14, 1)
        _Crimson ("Carmesí", Color) = (0.62, 0.035, 0.05, 1)
        _Silver ("Plata", Color) = (0.82, 0.86, 0.95, 1)
        _FmTime ("Tiempo (script)", Float) = 0
        _Intensity ("Intensidad de efectos", Range(0, 1)) = 1
        _Pulse ("Pulso del halo", Range(0, 1)) = 0.35
        _Lines ("Líneas de energía", Range(0, 1)) = 0.6
        _Glints ("Destellos de metal", Range(0, 1)) = 0.5
        _Vignette ("Viñeta", Range(0, 1)) = 0.75
        _Contrast ("Alto contraste (más oscuro)", Range(0, 1)) = 0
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
            #pragma target 2.0
            #include "UnityCG.cginc"

            struct appdata { float4 vertex : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; };

            sampler2D _MainTex;
            fixed4 _Color, _Base, _Smoke, _Crimson, _Silver;
            float _FmTime, _Intensity, _Pulse, _Lines, _Glints, _Vignette, _Contrast;

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color * _Color;
                return o;
            }

            float hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float vnoise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = hash21(i), b = hash21(i + float2(1, 0)), c = hash21(i + float2(0, 1)), d = hash21(i + float2(1, 1));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float2 uv = i.uv;
                float t = _FmTime;
                float2 c = uv - 0.5;
                float aspect = 1.78;
                float2 pc = float2(c.x * aspect, c.y);
                float r = length(pc);

                // base: grafito con un degradado vertical suave
                float3 col = lerp(_Base.rgb * 1.6, _Base.rgb, saturate(uv.y * 1.15));

                // humo estilizado: dos capas con parallax, muy lentas
                float2 sp = uv * float2(3.0, 2.0);
                float smoke = vnoise(sp + float2(t * 0.035, t * 0.012)) * 0.65 + vnoise(sp * 2.1 - float2(t * 0.05, -t * 0.02)) * 0.35;
                smoke = smoothstep(0.35, 0.85, smoke);
                col = lerp(col, _Smoke.rgb, smoke * 0.55 * _Intensity);

                // halo carmesí central que respira (moderado) más un resplandor bajo
                float pulse = 1.0 + _Pulse * 0.25 * sin(t * 1.6);
                float halo = exp(-r * 3.1) * pulse;
                col += _Crimson.rgb * halo * 0.9 * _Intensity;
                col += _Crimson.rgb * exp(-abs(c.y + 0.5) * 6.0) * 0.18 * _Intensity;

                // líneas de energía diagonales: finas, con barrido lento
                float diag = dot(uv, float2(0.62, 0.78));
                float band = frac(diag * 9.0 - t * 0.09);
                float ln = smoothstep(0.0, 0.018, band) * (1.0 - smoothstep(0.018, 0.05, band));
                float lineMask = smoothstep(0.55, 0.05, r) * (0.35 + 0.65 * vnoise(float2(diag * 14.0, t * 0.1)));
                col += _Crimson.rgb * 1.7 * ln * lineMask * _Lines * _Intensity;

                // destellos de metal: chispas muy dispersas que parpadean
                float2 gp = uv * float2(60.0 * aspect, 60.0);
                float g = hash21(floor(gp));
                float tw = 0.5 + 0.5 * sin(t * 2.3 + g * 40.0);
                float2 cell = frac(gp) - 0.5;
                float soft = smoothstep(0.32, 0.0, length(cell));            // punto suave, no un cuadrado
                float spark = step(0.9965, g) * tw * soft * smoothstep(0.7, 0.1, r);
                col += _Silver.rgb * spark * 0.9 * _Glints * _Intensity;

                // viñeta y alto contraste (más oscuro para que el texto destaque)
                float vig = 1.0 - _Vignette * smoothstep(0.25, 0.95, r);
                col *= vig;
                col *= lerp(1.0, 0.6, _Contrast);

                return fixed4(saturate(col), 1.0) * i.color;
            }
            ENDCG
        }
    }
    Fallback "UI/Default"
}
