// Fight Maniacs · aura del luchador (URP). Capa aditiva que se dibuja encima del modelo (segundo material del renderer):
// - Furia (_Fury): contorno brillante (fresnel) con un dibujo animado propio de cada luchador (_Style, ver AuraStyle):
//   llamas, relámpago, agua, viento, magma, chispas, serpiente, pétalos, jaula o dos artes; colores _AuraColor y _AuraColor2.
// - Destello (_Flash): blanco al recibir un golpe, rojo al quebrarse una zona, naranja al romperse la guardia.
// - Aturdido (_Daze): remolino violeta y amarillo que gira alrededor del cuerpo cuando queda «tocado» tras un combo.
// Colores HDR (>1) para que el bloom del postprocesado los haga brillar. Con _Fury = _Flash = _Daze = 0 no aporta nada.
Shader "FightManiacs/FighterAura"
{
    Properties
    {
        [HDR] _AuraColor ("Color del aura", Color) = (2.4, 1.1, 0.25, 1)
        [HDR] _AuraColor2 ("Segundo color del aura", Color) = (2.4, 2.0, 0.8, 1)
        [HDR] _FlashColor ("Color del destello", Color) = (2, 2, 2, 1)
        _Style ("Dibujo (AuraStyle)", Range(0, 9)) = 0
        _Fury ("Furia", Range(0, 2)) = 0
        _Flash ("Destello", Range(0, 1)) = 0
        _Daze ("Aturdido", Range(0, 1)) = 0
        _RimPower ("Dureza del contorno", Range(0.5, 8)) = 2.4
        _Inflate ("Hinchado (m)", Range(0, 0.05)) = 0.012
        _FlameScale ("Escala del dibujo", Float) = 6
        _FlameSpeed ("Velocidad del dibujo", Float) = 2.2
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent+10" "RenderType" = "Transparent" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Aura"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            ZTest LEqual
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _AuraColor;
                half4 _AuraColor2;
                half4 _FlashColor;
                half _Style;
                half _Fury;
                half _Flash;
                half _Daze;
                half _RimPower;
                half _Inflate;
                half _FlameScale;
                half _FlameSpeed;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
                float3 viewWS : TEXCOORD1;
                float3 positionWS : TEXCOORD2;
                float3 originWS : TEXCOORD3;
            };

            float Hash(float3 p)
            {
                p = frac(p * 0.3183099 + 0.1);
                p *= 17.0;
                return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
            }

            float Noise(float3 x)
            {
                float3 i = floor(x);
                float3 f = frac(x);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(
                    lerp(lerp(Hash(i + float3(0, 0, 0)), Hash(i + float3(1, 0, 0)), f.x),
                         lerp(Hash(i + float3(0, 1, 0)), Hash(i + float3(1, 1, 0)), f.x), f.y),
                    lerp(lerp(Hash(i + float3(0, 0, 1)), Hash(i + float3(1, 0, 1)), f.x),
                         lerp(Hash(i + float3(0, 1, 1)), Hash(i + float3(1, 1, 1)), f.x), f.y), f.z);
            }

            float Flames(float3 q, float t)
            {
                return Noise(float3(q.x, q.y - t * 2.0, q.z)) * 0.65
                     + Noise(float3(q.x * 2.1, q.y * 2.1 - t * 3.3, q.z * 2.1)) * 0.35;
            }

            float Veins(float3 q, float t)
            {
                float n = Noise(q * 0.7 + float3(0, -t * 0.6, 0));
                return 0.25 + (1.0 - saturate(abs(n - 0.5) * 6.0)) * 1.2;
            }

            // Dibujo 0..1+ según el estilo. rel = posición respecto al origen del objeto; ang = ángulo alrededor del eje vertical.
            float Pattern(int style, float3 q, float3 rel, float ang, float t)
            {
                if (style == 1) // relámpago: grietas finas que cambian a saltos y parpadean
                {
                    float n = Noise(q * 1.5 + float3(0, 0, floor(t * 8.0) * 3.1));
                    float crack = 1.0 - saturate(abs(n - 0.5) * 14.0);
                    return crack * 1.7 * (0.55 + 0.45 * step(0.45, frac(t * 5.3)));
                }
                if (style == 2) // agua: ondas horizontales que fluyen
                {
                    float w = sin(rel.y * 18.0 - t * 4.0 + Noise(q * 0.8 + t * 0.5) * 4.0);
                    return 0.35 + 0.75 * smoothstep(0.3, 1.0, w);
                }
                if (style == 3) // viento: espiral que gira
                {
                    float s = sin(ang * 3.0 + rel.y * 10.0 - t * 5.0);
                    return 0.3 + 0.9 * smoothstep(0.55, 1.0, s);
                }
                if (style == 4) return Veins(q, t); // magma
                if (style == 5) // chispas que suben
                {
                    float n = Hash(floor(float3(q.x * 2.0, q.y * 2.0 - t * 6.0, q.z * 2.0)));
                    return 0.3 + step(0.86, n) * 2.2;
                }
                if (style == 6) // serpiente: humo enroscado lento
                {
                    float s = sin(ang * 2.0 - rel.y * 6.0 + t * 1.6 + Noise(q * 0.6) * 3.0);
                    return 0.25 + 0.8 * smoothstep(0.2, 1.0, s) * Noise(q * 0.9 + float3(0, t * 0.4, 0));
                }
                if (style == 7) // pétalos: manchas suaves que caen
                {
                    float3 c = float3(q.x * 1.2, q.y * 1.2 + t * 1.5, q.z * 1.2);
                    float n = Noise(c);
                    return 0.3 + smoothstep(0.62, 0.8, n) * 1.6;
                }
                if (style == 8) // jaula: rejilla de neón que late
                {
                    float gy = 1.0 - saturate(abs(frac(rel.y * 6.0) - 0.5) * 10.0);
                    float ga = 1.0 - saturate(abs(frac(ang * 1.2732) - 0.5) * 10.0); // 8 barras alrededor
                    return 0.2 + max(gy, ga) * (1.1 + 0.5 * sin(t * 6.0 - rel.y * 4.0));
                }
                if (style == 9) // dos artes: llamas en un lado, vetas en el otro, mezcladas en el centro
                {
                    float side = smoothstep(-0.6, 0.6, sin(ang));
                    return lerp(Flames(q, t), Veins(q, t), side);
                }
                return Flames(q, t);
            }

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 n = TransformObjectToWorldNormal(v.normalOS);
                float3 p = TransformObjectToWorld(v.positionOS.xyz) + n * (_Inflate * saturate(_Fury + _Flash + _Daze));
                o.positionWS = p;
                o.normalWS = n;
                o.viewWS = GetWorldSpaceViewDir(p);
                o.originWS = TransformObjectToWorld(float3(0, 0, 0));
                o.positionCS = TransformWorldToHClip(p);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 n = normalize(i.normalWS);
                float3 v = normalize(i.viewWS);
                float rim = pow(1.0 - saturate(dot(n, v)), _RimPower);

                float t = _Time.y * _FlameSpeed;
                float3 q = i.positionWS * _FlameScale;
                float3 rel = i.positionWS - i.originWS;
                float ang = atan2(rel.x, rel.z);
                int style = (int)round(_Style);
                float pattern = Pattern(style, q, rel, ang, t);

                float fury = _Fury * saturate(rim * 1.1 + rim * (pattern - 0.4) * 2.6 + rim * rim * 0.8);
                // El dibujo también sobre el cuerpo (no solo en el contorno), para que cada estilo se reconozca de frente.
                float body = _Fury * saturate(pattern - 0.55) * 0.45;
                float3 aura = lerp(_AuraColor.rgb, _AuraColor2.rgb, saturate(pattern - 0.6));
                if (style == 9) aura = lerp(_AuraColor.rgb, _AuraColor2.rgb, smoothstep(-0.6, 0.6, sin(ang)));

                // Aturdido: dos bandas que giran (violeta y amarillo), más fuertes en el contorno.
                float swirl = sin(ang * 2.0 - _Time.y * 6.0 + rel.y * 3.0);
                float3 dazeCol = lerp(float3(1.6, 0.35, 2.6), float3(2.6, 2.2, 0.4), step(0.0, swirl));
                float daze = _Daze * (0.35 + 0.65 * rim) * smoothstep(0.35, 1.0, abs(swirl));

                float3 col = aura * fury * (0.55 + pattern)
                           + aura * body
                           + _FlashColor.rgb * _Flash * (0.3 + rim)
                           + dazeCol * daze;
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
