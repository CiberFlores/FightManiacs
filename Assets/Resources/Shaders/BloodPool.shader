// Fight Maniacs · mancha de sangre en el suelo (URP). Usa el alfa de la salpicadura (_BaseMap) como grosor del charco: relieve
// con su pendiente, brillo húmedo de la luz principal y reflejo del cielo en ángulo rasante; borde más oscuro donde el charco es
// fino. _Dry (0 recién caída, 1 seca) apaga el brillo y oscurece. _BaseColor.a funde la mancha al retirarse (StainPool).
Shader "FightManiacs/Fx/BloodPool"
{
    Properties
    {
        _BaseMap ("Salpicadura", 2D) = "white" {}
        _BaseColor ("Tinte", Color) = (1, 1, 1, 1)
        _Dry ("Seca", Range(0, 1)) = 0
        _Fresh ("Color fresco", Color) = (0.42, 0.012, 0.018, 1)
        _Dark ("Color seco", Color) = (0.10, 0.004, 0.006, 1)
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-10" "RenderType" = "Transparent" "IgnoreProjector" = "True" }

        Pass
        {
            Name "BloodPool"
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
                float4 _BaseMap_TexelSize;
                half4 _BaseColor;
                half _Dry;
                half4 _Fresh;
                half4 _Dark;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 positionWS : TEXCOORD1; half4 color : COLOR; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                o.color = v.color;
                return o;
            }

            half Thick(float2 uv) { return SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).a; }

            half4 frag(Varyings i) : SV_Target
            {
                half t = Thick(i.uv);
                if (t < 0.01) discard;
                float e = _BaseMap_TexelSize.x * 2.0;
                half gx = Thick(i.uv + float2(e, 0)) - Thick(i.uv - float2(e, 0));
                half gy = Thick(i.uv + float2(0, e)) - Thick(i.uv - float2(0, e));
                // El quad está tumbado en el suelo: la normal sale hacia arriba, inclinada por la pendiente del charco.
                float3 n = normalize(float3(-gx * 1.8, 1.0, -gy * 1.8));
                float3 v = normalize(GetWorldSpaceViewDir(i.positionWS));
                Light main = GetMainLight();
                // Partículas (2026-11-22): el rojo del color de la partícula es la humedad (1 recién caída, 0 seca) y su alfa funde la mancha.
                half dry = max(_Dry, 1.0 - i.color.r);
                half wet = 1.0 - dry;
                half spec = pow(saturate(dot(n, normalize(main.direction + v))), lerp(20.0, 140.0, wet)) * (0.15 + 1.8 * wet);
                half fres = pow(1.0 - saturate(dot(n, v)), 5.0) * 0.45 * wet;
                half3 sky = SampleSH(reflect(-v, n));
                half rimDark = smoothstep(0.0, 0.45, t);                                   // borde fino más oscuro
                half3 baseCol = lerp(_Dark.rgb, _Fresh.rgb, rimDark * (1.0 - dry * 0.7));
                half diff = saturate(dot(n, main.direction)) * 0.6 + 0.4;
                half3 col = baseCol * diff * main.color + spec * main.color + fres * sky;
                half alpha = smoothstep(0.02, 0.25, t) * lerp(0.95, 0.85, dry) * _BaseColor.a * i.color.a;
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
