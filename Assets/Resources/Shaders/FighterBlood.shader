// Fight Maniacs · sangre sobre el cuerpo del luchador (URP). Capa que se dibuja encima del modelo (material extra del renderer,
// sobre una submalla que reúne toda la malla). La malla lleva horneados (FighterBlood.Bake):
//   TEXCOORD2.xyz = posición de reposo normalizada (~metros): el dibujo se queda pegado a la piel aunque el cuerpo se mueva.
//   TEXCOORD3     = peso de cada zona (cabeza, torso, brazos, piernas) según los huesos que mueven el vértice.
// _Zones = sangre de cada zona (0..1, crece con el daño recibido ahí). Dibujo: chorretones que bajan (ruido estirado en vertical)
// y salpicaduras; donde hay más sangre es más espesa y oscura. Húmeda (_Wet) brilla con la luz principal; al secarse se apaga y
// oscurece. Con _Zones = 0 no dibuja nada (descarta todos los píxeles).
Shader "FightManiacs/FighterBlood"
{
    Properties
    {
        _Zones ("Sangre por zona (cabeza, torso, brazos, piernas)", Vector) = (0, 0, 0, 0)
        _Wet ("Humedad (brillo)", Range(0, 1)) = 1
        _Fresh ("Color fresco", Color) = (0.30, 0.008, 0.014, 1)
        _Dark ("Color seco / espeso", Color) = (0.075, 0.0, 0.004, 1)
        _Scale ("Escala del dibujo", Float) = 7
        _Seed ("Semilla", Float) = 0
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent+5" "RenderType" = "Transparent" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Blood"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Offset -1, -1
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Zones;
                half _Wet;
                half4 _Fresh;
                half4 _Dark;
                float _Scale;
                float _Seed;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float3 rest : TEXCOORD2;
                float4 zones : TEXCOORD3;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 rest : TEXCOORD2;
                float amount : TEXCOORD3;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.rest = v.rest;
                o.amount = dot(saturate(v.zones), _Zones);
                return o;
            }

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
                return lerp(lerp(lerp(Hash(i + float3(0, 0, 0)), Hash(i + float3(1, 0, 0)), f.x),
                                 lerp(Hash(i + float3(0, 1, 0)), Hash(i + float3(1, 1, 0)), f.x), f.y),
                            lerp(lerp(Hash(i + float3(0, 0, 1)), Hash(i + float3(1, 0, 1)), f.x),
                                 lerp(Hash(i + float3(0, 1, 1)), Hash(i + float3(1, 1, 1)), f.x), f.y), f.z);
            }

            float Fbm(float3 p)
            {
                return Noise(p) * 0.55 + Noise(p * 2.13 + 7.1) * 0.3 + Noise(p * 4.37 + 3.3) * 0.15;
            }

            // Altura del dibujo (0..1): chorretones verticales + salpicaduras.
            float Pattern(float3 r)
            {
                float3 q = r * _Scale + _Seed;
                float drips = Fbm(float3(q.x * 2.8, q.y * 0.2, q.z * 2.8));           // hilos finos que bajan (cinematográfica, 2026-11-22)
                float splat = Fbm(q * 1.6 + 11.0) * 0.82;                              // la herida: manchas menores que los hilos
                float specks = step(0.9, Noise(q * 6.5 + 5.0)) * 0.55;                 // gotitas sueltas, pocas
                return max(max(drips, splat * 0.92), specks);
            }

            half4 frag(Varyings i) : SV_Target
            {
                float a = saturate(i.amount);
                if (a < 0.005) discard;
                float h = Pattern(i.rest);
                float t = 1.0 - a * 0.5;                                              // más daño -> más superficie, como mucho la mitad
                float cover = smoothstep(t, t + 0.05, h);
                if (cover < 0.01) discard;
                float thick = saturate((h - t) / 0.25);

                // Relieve húmedo: normal perturbada con la pendiente del dibujo en pantalla.
                float3 n = normalize(i.normalWS);
                float dx = ddx(h), dy = ddy(h);
                float3 tx = ddx(i.positionWS), ty = ddy(i.positionWS);
                n = normalize(n - (dx * normalize(tx) + dy * normalize(ty)) * 2.5);

                Light main = GetMainLight();
                float3 v = normalize(GetWorldSpaceViewDir(i.positionWS));
                float3 hv = normalize(main.direction + v);
                half diff = saturate(dot(n, main.direction)) * 0.75 + 0.25;
                half3 amb = SampleSH(n) * 0.35;
                half gloss = lerp(30.0, 160.0, _Wet);
                half spec = pow(saturate(dot(n, hv)), gloss) * (0.2 + 1.1 * _Wet) * (0.4 + 0.6 * thick);
                half rim = pow(1.0 - saturate(dot(n, v)), 4.0) * 0.25 * _Wet;

                half3 baseCol = lerp(_Fresh.rgb, _Dark.rgb, saturate(thick * 0.7 + (1.0 - _Wet) * 0.5));
                half3 col = baseCol * (diff * main.color + amb) + (spec + rim) * main.color;
                return half4(col, cover * lerp(0.84, 0.97, thick));
            }
            ENDHLSL
        }
    }
    FallBack Off
}
