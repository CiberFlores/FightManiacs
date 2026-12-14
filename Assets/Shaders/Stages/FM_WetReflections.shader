// Fight Maniacs · reflejos de las luces del escenario en el suelo mojado (URP, 2026-12-09, DISTRITO DE LA LUNA ROJA).
// URP no tiene reflejos de pantalla y la sonda horneada solo devuelve el cielo, que desde la cámara de combate nunca cae en el
// suelo. Este pase es el SEGUNDO material de cada módulo del suelo: la misma malla se dibuja otra vez, aditiva y sin escribir
// profundidad, y añade en los charcos la veta que haría cada fuente (neón, fuego, barandilla) en un espejo de agua visto desde
// la cámara actual: el punto donde se refleja la fuente y una mancha alargada hacia la cámara, rota por las ondas del normal.
// Las fuentes las pasa StageWetReflections en variables globales (_FMWetPos: posición y ancho; _FMWetCol: color e intensidad
// lineales y largo); sin fuentes (_FMWetCount = 0) no añade nada.
Shader "FightManiacs/Stage/WetReflections"
{
    Properties
    {
        _MSMap ("Metálico y suavidad de URP (alfa = suavidad)", 2D) = "black" {}
        _BumpMap ("Normal (ondas)", 2D) = "bump" {}
        _Strength ("Intensidad", Float) = 1
        _Puddle ("Charco: suavidad mínima y máxima", Vector) = (0.6, 0.88, 0, 0)
        _Damp ("Hormigón húmedo (fracción del reflejo)", Range(0, 1)) = 0.2
        _Ripple ("Distorsión de las ondas (m)", Float) = 0.08
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-60" "RenderType" = "Transparent" "IgnoreProjector" = "True" }

        Pass
        {
            Name "WetReflections"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            ZTest LEqual
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MSMap); SAMPLER(sampler_MSMap);
            TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _MSMap_ST;
                float4 _BumpMap_ST;
                half _Strength;
                float4 _Puddle;
                half _Damp;
                float _Ripple;
            CBUFFER_END

            float4 _FMWetPos[12];     // xyz: fuente en el mundo; w: ancho de la veta (m)
            float4 _FMWetCol[12];     // rgb: color lineal × intensidad; a: largo de la veta hacia la cámara (m)
            float _FMWetCount;

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float4 tangentOS : TANGENT; float2 uv : TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 tangentWS : TEXCOORD2;
                float3 bitangentWS : TEXCOORD3;
                float fogFactor : TEXCOORD4;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                VertexNormalInputs n = GetVertexNormalInputs(v.normalOS, v.tangentOS);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.uv = v.uv;
                o.tangentWS = n.tangentWS;
                o.bitangentWS = n.bitangentWS;
                o.fogFactor = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                int count = (int)_FMWetCount;
                half s = SAMPLE_TEXTURE2D(_MSMap, sampler_MSMap, i.uv).a;
                half wet = max(smoothstep(_Puddle.x, _Puddle.y, s), _Damp);
                half3 nt = UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, i.uv));
                float3 dn = nt.x * i.tangentWS + nt.y * i.bitangentWS;
                float2 rip = dn.xz * _Ripple;

                float3 C = _WorldSpaceCameraPos;
                float3 X = i.positionWS;
                float hc = max(C.y - X.y, 0.05);
                float3 V = normalize(X - C);
                half F = lerp(0.3h, 1.0h, (half)pow(1.0 - saturate(-V.y), 3.0));   // más reflejo cuanto más rasante

                float3 sum = 0;
                [loop] for (int k = 0; k < 12; k++)
                {
                    if (k >= count) break;
                    float4 P = _FMWetPos[k];
                    float4 Cc = _FMWetCol[k];
                    float h = max(P.y - X.y, 0.02);
                    float t = hc / (hc + h);                                     // la recta cámara → fuente reflejada cruza el suelo en I
                    float2 I = C.xz + t * (P.xz - C.xz);
                    float2 toCam = C.xz - I;
                    float lc = length(toCam);
                    float2 d = lc > 1e-3 ? toCam / lc : float2(0, -1);
                    float2 o = X.xz + rip - I;
                    float along = dot(o, d);                                     // hacia la cámara: veta larga; hacia atrás, corta
                    float across = o.x * d.y - o.y * d.x;
                    float L = Cc.a * (along > 0 ? 1.0 : 0.3);
                    float w = P.w;
                    float a2 = across * across, l2 = along * along;
                    float g = exp(-a2 / (w * w) - l2 / (L * L));
                    g += 0.15 * exp(-a2 / (9.0 * w * w) - l2 / (2.25 * L * L));  // color que se reparte alrededor
                    sum += Cc.rgb * g;
                }
                half3 c = (half3)sum * F * wet * _Strength;
                c = MixFogColor(c, half3(0, 0, 0), i.fogFactor);
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
