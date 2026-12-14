// Fight Maniacs · ventanas encendidas de la ciudad lejana (URP, 2026-12-09, DISTRITO DE LA LUNA ROJA).
// Las texturas de Tripo de los edificios son un atlas troceado: casi no traen ventanas encendidas y no se pueden pintar por UV.
// Este pase es el SEGUNDO material de cada bloque y torre: la misma malla se dibuja otra vez, aditiva y sin escribir profundidad,
// con una rejilla de ventanas en el espacio del objeto (medida en metros, con la escala del objeto) solo en las caras verticales.
// Cada celda decide al azar si está encendida, su color (cálido o rosado) y su brillo; la niebla del escenario la apaga con la
// distancia.
Shader "FightManiacs/Stage/CityWindows"
{
    Properties
    {
        [HDR] _WinA ("Ventana cálida", Color) = (1, 0.5, 0.25, 1)
        [HDR] _WinB ("Ventana rosada", Color) = (1, 0.25, 0.42, 1)
        _WinCell ("Celda: ancho y alto (m)", Vector) = (2.4, 3.2, 0, 0)
        _WinRect ("Hueco en la celda: ancho y alto (fracción)", Vector) = (0.55, 0.5, 0, 0)
        _WinFill ("Ventanas encendidas (fracción)", Range(0, 1)) = 0.38
        _WinIntensity ("Intensidad", Float) = 1.6
        _Seed ("Semilla", Float) = 0
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-70" "RenderType" = "Transparent" "IgnoreProjector" = "True" }

        Pass
        {
            Name "CityWindows"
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

            CBUFFER_START(UnityPerMaterial)
                half4 _WinA;
                half4 _WinB;
                float4 _WinCell;
                float4 _WinRect;
                half _WinFill;
                half _WinIntensity;
                float _Seed;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionMS : TEXCOORD0;      // espacio del objeto, en metros (con su escala)
                float3 normalOS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                float fogFactor : TEXCOORD3;
            };

            float Hash(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }

            Varyings vert(Attributes v)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                float3 sc = float3(length(UNITY_MATRIX_M._m00_m10_m20), length(UNITY_MATRIX_M._m01_m11_m21), length(UNITY_MATRIX_M._m02_m12_m22));
                o.positionCS = p.positionCS;
                o.positionMS = v.positionOS.xyz * sc;
                o.normalOS = v.normalOS;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.fogFactor = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 n = normalize(i.normalOS);
                half vertical = saturate((0.55 - abs(normalize(i.normalWS).y)) / 0.3);   // solo paredes
                bool alongX = abs(n.z) >= abs(n.x);                                      // cara que mira a ±Z: ventanas a lo largo de X
                float u = alongX ? i.positionMS.x : i.positionMS.z;
                float face = alongX ? (n.z > 0 ? 1 : 2) : (n.x > 0 ? 3 : 4);
                float2 q = float2(u, i.positionMS.y) / _WinCell.xy;
                float2 cell = floor(q);
                float2 f = frac(q) - 0.5;
                float2 hw = _WinRect.xy * 0.5;
                float2 edge = smoothstep(hw + 0.06, hw - 0.06, abs(f));
                float hole = edge.x * edge.y;
                float2 id = cell + float2(face * 37.1 + _Seed, face * 11.7);
                float on = step(Hash(id), _WinFill);
                half3 col = lerp(_WinA.rgb, _WinB.rgb, Hash(id + 7.3));
                half lvl = 0.45 + 0.75 * Hash(id + 3.1);
                half3 c = col * (hole * on * lvl * vertical * _WinIntensity);
                c = MixFogColor(c, half3(0, 0, 0), i.fogFactor);
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
