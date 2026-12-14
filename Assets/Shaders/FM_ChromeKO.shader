// Metal cromado de las letras «K.O.» de Fight Maniacs (original, 2026-11-24).
// Matcap (reflejo de estudio pintado por código, ver KoLettersBuilder): no depende de las luces del escenario, así las letras se ven
// igual de metálicas en los 10 escenarios. Encima: grietas Voronoi con núcleo incandescente (solo en las caras planas), canto rojo
// (Fresnel), barrido de brillo, destello blanco del impacto y disolución para desaparecer. Todo lo anima KoLetters por propiedades.
Shader "FightManiacs/KO/ChromeMatcap"
{
    Properties
    {
        _MatCap ("Matcap (reflejo)", 2D) = "gray" {}
        _Tint ("Tinte del metal", Color) = (1,1,1,1)
        _Brightness ("Brillo", Range(0, 3)) = 1
        [HDR] _CrackColor ("Grietas (núcleo)", Color) = (4, 0.35, 0.12, 1)
        _Cracks ("Cantidad de grietas", Range(0, 1)) = 0
        _CrackScale ("Escala de grietas", Float) = 1.7
        _CrackWidth ("Grosor de grietas", Range(0.005, 0.2)) = 0.03
        [HDR] _RimColor ("Canto rojo", Color) = (2.2, 0.12, 0.06, 1)
        _RimPower ("Caída del canto", Range(0.5, 8)) = 2.6
        _Heat ("Calor (brillo rojo general)", Range(0, 1)) = 0
        _Shine ("Barrido de brillo (posición)", Float) = -9
        _Flash ("Destello", Range(0, 1)) = 0
        _Dissolve ("Disolución", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry+50" "IgnoreProjector"="True" }
        Cull Back
        ZWrite On
        ZTest LEqual

        Pass
        {
            Name "Unlit"
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; };
            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 nView : TEXCOORD0;
                float3 objPos : TEXCOORD1;
                float3 objNormal : TEXCOORD2;
                float3 nWorld : TEXCOORD3;
                float3 viewWorld : TEXCOORD4;
            };

            sampler2D _MatCap;
            float4 _Tint, _CrackColor, _RimColor;
            float _Brightness, _Cracks, _CrackScale, _CrackWidth, _RimPower, _Heat, _Shine, _Flash, _Dissolve;

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.nView = normalize(mul((float3x3)UNITY_MATRIX_IT_MV, v.normal));
                o.objPos = v.vertex.xyz;
                o.objNormal = v.normal;
                o.nWorld = UnityObjectToWorldNormal(v.normal);
                o.viewWorld = WorldSpaceViewDir(v.vertex);
                return o;
            }

            float2 hash22(float2 p)
            {
                p = float2(dot(p, float2(127.1, 311.7)), dot(p, float2(269.5, 183.3)));
                return frac(sin(p) * 43758.5453);
            }

            // Distancia al borde de celda de Voronoi (F2 - F1): 0 sobre la grieta.
            float voronoiEdge(float2 p)
            {
                float2 n = floor(p), f = frac(p);
                float f1 = 8, f2 = 8;
                for (int j = -1; j <= 1; j++)
                for (int i = -1; i <= 1; i++)
                {
                    float2 g = float2(i, j);
                    float2 o = hash22(n + g);
                    float d = length(g + o - f);
                    if (d < f1) { f2 = f1; f1 = d; } else if (d < f2) f2 = d;
                }
                return f2 - f1;
            }

            float noise3(float3 p)
            {
                return frac(sin(dot(floor(p * 9.0), float3(12.9898, 78.233, 37.719))) * 43758.5453);
            }

            float4 frag(v2f i) : SV_Target
            {
                clip(noise3(i.objPos) - _Dissolve * 1.001);

                float2 muv = i.nView.xy * 0.5 + 0.5;
                float3 col = tex2D(_MatCap, muv).rgb * _Tint.rgb * _Brightness;

                // Grietas solo en las caras planas (frontal y trasera), con el núcleo incandescente y un halo oscuro alrededor.
                float flat = step(0.9, abs(i.objNormal.z));
                float e = voronoiEdge(i.objPos.xy * _CrackScale + 3.7);
                float core = 1 - smoothstep(0.0, _CrackWidth, e);
                float halo = 1 - smoothstep(_CrackWidth, _CrackWidth * 3.5, e);
                float crack = flat * _Cracks;
                col *= 1 - 0.55 * halo * crack;
                col = lerp(col, _CrackColor.rgb, core * crack);

                // Canto rojo (Fresnel) y calor general.
                float ndv = saturate(dot(normalize(i.nWorld), normalize(i.viewWorld)));
                float rim = pow(1 - ndv, _RimPower);
                col += _RimColor.rgb * rim * (0.35 + _Heat);
                col += float3(0.55, 0.04, 0.02) * _Heat * 0.6;

                // Barrido de brillo diagonal.
                float s = i.objPos.x * 0.8 + i.objPos.y * 0.45 - _Shine;
                col += float3(1.0, 0.96, 0.92) * exp(-s * s * 18.0) * 0.9;

                col = lerp(col, float3(1.6, 1.55, 1.5), _Flash);
                return float4(col, 1);
            }
            ENDCG
        }
    }
    Fallback Off
}
