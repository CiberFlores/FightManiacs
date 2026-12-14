// Fight Maniacs · gota de sangre (partículas, URP). La partícula estirada por la velocidad se ilumina como una gota con volumen:
// normal de esfera reconstruida desde el disco de la textura, luz principal con un brillo húmedo pequeño y un borde más oscuro.
// Color por partícula (vertex color) y _BaseColor como tinte; _BaseMap es el disco suave de la gota.
Shader "FightManiacs/Fx/BloodDrop"
{
    Properties
    {
        _BaseMap ("Disco", 2D) = "white" {}
        _BaseColor ("Tinte", Color) = (1, 1, 1, 1)
        _Gloss ("Brillo", Range(0, 1)) = 0.85
        [Toggle] _Trail ("Hilo (estela de partícula)", Float) = 0
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" "PreviewType" = "Plane" }

        Pass
        {
            Name "BloodDrop"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half _Gloss;
                half _Trail;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.color = v.color * _BaseColor;
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half mask = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).a;
                float2 d = i.uv * 2.0 - 1.0;
                // Hilo (estela): sección redonda a lo ancho (uv.y) y se afina hacia la cola (uv.x = 1).
                if (_Trail > 0.5) { d = float2(0.0, i.uv.y * 2.0 - 1.0); mask = saturate(1.0 - d.y * d.y) * (1.0 - i.uv.x * 0.6); }
                float r2 = saturate(dot(d, d));
                // Normal de la gota en espacio de vista -> mundo.
                float3 nV = normalize(float3(d.x, d.y, sqrt(1.0 - r2) + 0.15));
                float3 n = normalize(mul((float3x3)UNITY_MATRIX_I_V, nV));
                float3 v = normalize(mul((float3x3)UNITY_MATRIX_I_V, float3(0, 0, 1)));
                Light main = GetMainLight();
                half diff = saturate(dot(n, main.direction)) * 0.6 + 0.4;
                half spec = pow(saturate(dot(n, normalize(main.direction + v))), 80.0) * 1.0 * _Gloss; // brillo pequeño y contenido (2026-11-22)
                half edge = smoothstep(0.35, 1.0, r2);
                half3 col = i.color.rgb * diff * lerp(1.0, 0.45, edge) + spec * main.color * half3(1.0, 0.72, 0.68);
                return half4(col, i.color.a * mask);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
