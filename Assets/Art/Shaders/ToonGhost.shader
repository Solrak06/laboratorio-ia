// Variante TRANSPARENTE del toon (copias de entrenamiento: se ven "fantasma" para distinguir al protagonista).
// Sombreado caricaturesco para URP: dos tonos (luz / sombra tintada), borde de luz suave,
// sombras proyectadas y oclusion ambiental. Pensado para el estilo ilustrado del laboratorio.
Shader "Laboratorio/ToonGhost"
{
    Properties
    {
        _BaseColor ("Color", Color) = (1,1,1,1)
        _BaseMap ("Textura", 2D) = "white" {}
        _ShadeColor ("Tinte de sombra", Color) = (0.72, 0.64, 0.66, 1)
        _ShadeThreshold ("Umbral luz/sombra", Range(0,1)) = 0.5
        _ShadeSoftness ("Suavidad del corte", Range(0.001,0.3)) = 0.04
        _RimColor ("Color de borde", Color) = (1, 0.96, 0.9, 1)
        _RimStrength ("Intensidad de borde", Range(0,1)) = 0.18
        _SpecStrength ("Brillo", Range(0,1)) = 0.0
        _EmissionColor ("Emision", Color) = (0,0,0,0)
        _Smoothness ("Smoothness (sin uso)", Range(0,1)) = 0.5
        _Alpha ("Opacidad", Range(0,1)) = 0.35
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite On
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor; float4 _BaseMap_ST; float4 _ShadeColor; float4 _RimColor; float4 _EmissionColor;
                float _ShadeThreshold; float _ShadeSoftness; float _RimStrength; float _SpecStrength; float _Smoothness; float _Alpha;
            CBUFFER_END
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 normalWS : TEXCOORD1; float3 positionWS : TEXCOORD2; float fogFactor : TEXCOORD3; UNITY_VERTEX_INPUT_INSTANCE_ID };

            Varyings vert (Attributes i)
            {
                Varyings o; UNITY_SETUP_INSTANCE_ID(i); UNITY_TRANSFER_INSTANCE_ID(i, o);
                VertexPositionInputs p = GetVertexPositionInputs(i.positionOS.xyz);
                o.positionCS = p.positionCS; o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(i.normalOS);
                o.uv = TRANSFORM_TEX(i.uv, _BaseMap);
                o.fogFactor = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            half4 frag (Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                float3 n = normalize(i.normalWS);
                float3 v = normalize(GetWorldSpaceViewDir(i.positionWS));
                Light L = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                float halfLambert = dot(n, L.direction) * 0.5 + 0.5;
                float lit = halfLambert * lerp(0.35, 1.0, L.shadowAttenuation);
                float band = smoothstep(_ShadeThreshold - _ShadeSoftness, _ShadeThreshold + _ShadeSoftness, lit);
                half3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb * _BaseColor.rgb;
                half3 col = lerp(albedo * _ShadeColor.rgb, albedo, band) * lerp(half3(1,1,1), L.color, 0.6);
                // luz ambiente del cielo (mas desde arriba que desde el suelo) y rebote suave
                col += albedo * SampleSH(n) * 0.22;
                col += albedo * saturate(n.y) * 0.04;
                float rim = pow(1.0 - saturate(dot(n, v)), 3.0) * band;
                col += _RimColor.rgb * rim * _RimStrength;
                float3 h = normalize(L.direction + v);
                col += step(0.97, dot(n, h)) * _SpecStrength * band;
                #if defined(_SCREEN_SPACE_OCCLUSION)
                    AmbientOcclusionFactor ao = GetScreenSpaceAmbientOcclusion(GetNormalizedScreenSpaceUV(i.positionCS));
                    col *= lerp(1.0, ao.indirectAmbientOcclusion, 0.8);
                #endif
                col += _EmissionColor.rgb;
                // niebla por pixel (en planos enormes, interpolarla desde los vertices la exagera)
                col = MixFog(col, ComputeFogFactor(TransformWorldToHClip(i.positionWS).z));
                return half4(col, _Alpha * _BaseColor.a);
            }
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Lit"
}
