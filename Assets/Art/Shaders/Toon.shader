// Sombreado ilustrado para URP (v2): luz suave envolvente con el tinte de sombra de siempre, brillo especular
// GGX segun la suavidad, Fresnel, reflejo del entorno, oclusion ambiental, luces adicionales y MICRODETALLE
// procedural en espacio del objeto (se mueve con el personaje, no necesita UV):
//   _DetailKind 0 liso | 1 pelo/tela (ruido fino) | 2 metal pintado (cepillado + desconchones) | 3 madera (vetas)
//               4 goma (granulado) | 5 piel suave (poros apenas visibles) | 6 piedra/hormigon
// Mantiene las propiedades de la version anterior (_BaseColor, _ShadeColor, _RimStrength, _SpecStrength...).
Shader "Laboratorio/Toon"
{
    Properties
    {
        _BaseColor ("Color", Color) = (1,1,1,1)
        _BaseMap ("Textura", 2D) = "white" {}
        _ShadeColor ("Tinte de sombra", Color) = (0.72, 0.64, 0.66, 1)
        _ShadeThreshold ("Umbral luz/sombra", Range(0,1)) = 0.5
        _ShadeSoftness ("Suavidad del corte", Range(0.001,0.6)) = 0.22
        _RimColor ("Color de borde", Color) = (1, 0.96, 0.9, 1)
        _RimStrength ("Intensidad de borde", Range(0,1)) = 0.18
        _SpecStrength ("Brillo", Range(0,1)) = 0.0
        _EmissionColor ("Emision", Color) = (0,0,0,0)
        _Smoothness ("Suavidad (brillo GGX)", Range(0,1)) = 0.5
        _DetailKind ("Microdetalle (0-6)", Float) = 0
        _DetailScale ("Escala del detalle", Float) = 1
        _DetailStrength ("Fuerza del detalle", Range(0,1)) = 0.5
        _Wrap ("Luz envolvente", Range(0,1)) = 0.45
        _Subsurface ("Transluciencia calida", Range(0,1)) = 0
        _UseVertexColor ("Usar color de vertice", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _FORWARD_PLUS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor; float4 _BaseMap_ST; float4 _ShadeColor; float4 _RimColor; float4 _EmissionColor;
                float _ShadeThreshold; float _ShadeSoftness; float _RimStrength; float _SpecStrength; float _Smoothness;
                float _DetailKind; float _DetailScale; float _DetailStrength; float _Wrap; float _Subsurface; float _UseVertexColor;
            CBUFFER_END
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; float4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 normalWS : TEXCOORD1; float3 positionWS : TEXCOORD2;
                              float3 positionOS : TEXCOORD3; float3 normalOS : TEXCOORD4; float4 color : TEXCOORD5; UNITY_VERTEX_INPUT_INSTANCE_ID };

            Varyings vert (Attributes i)
            {
                Varyings o; UNITY_SETUP_INSTANCE_ID(i); UNITY_TRANSFER_INSTANCE_ID(i, o);
                VertexPositionInputs p = GetVertexPositionInputs(i.positionOS.xyz);
                o.positionCS = p.positionCS; o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(i.normalOS);
                o.positionOS = i.positionOS.xyz; o.normalOS = i.normalOS; o.color = _UseVertexColor > 0.5 ? i.color : float4(1,1,1,1);
                o.uv = TRANSFORM_TEX(i.uv, _BaseMap);
                return o;
            }

            // ------------------------------------------------------------ ruido (valor 3D suave y fbm)
            float hash13(float3 p) { p = frac(p * 0.1031); p += dot(p, p.zyx + 31.32); return frac((p.x + p.y) * p.z); }
            float vnoise(float3 p)
            {
                float3 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
                return lerp(lerp(lerp(hash13(i), hash13(i + float3(1,0,0)), f.x), lerp(hash13(i + float3(0,1,0)), hash13(i + float3(1,1,0)), f.x), f.y),
                            lerp(lerp(hash13(i + float3(0,0,1)), hash13(i + float3(1,0,1)), f.x), lerp(hash13(i + float3(0,1,1)), hash13(i + float3(1,1,1)), f.x), f.y), f.z);
            }
            float fbm(float3 p) { return vnoise(p) * 0.55 + vnoise(p * 2.03) * 0.28 + vnoise(p * 4.11) * 0.17; }

            // altura del microdetalle (0..1) y variacion de color (multiplicador) segun el tipo
            void Detalle(float3 q, float3 nOS, out float h, out float tint)
            {
                h = 0.5; tint = 1;
                int k = (int)round(_DetailKind);
                if (k == 1) { h = 0.5 + 0.25 * vnoise(q * 60); tint = lerp(0.94, 1.04, fbm(q * 4)); }                                     // pelo / tela: tono suave
                else if (k == 2)
                {   // metal pintado: tono uniforme con pequenos desconchones (mas oscuros) y algo de suciedad abajo
                    float des = smoothstep(0.74, 0.77, fbm(q * 6 + 3.1));
                    h = 0.5 - des * 0.4; tint = lerp(1.0, 0.72, des) * lerp(0.96, 1.03, fbm(q * 2.5));
                }
                else if (k == 3) { float v = sin((q.x + fbm(q * 3) * 0.35) * 40) * 0.5 + 0.5; h = v * 0.5 + vnoise(q * 90) * 0.2; tint = lerp(0.9, 1.05, v); } // madera
                else if (k == 4) { h = vnoise(q * 160); tint = lerp(0.92, 1.04, vnoise(q * 20)); }                                             // goma
                else if (k == 5) { h = 0.5; tint = lerp(0.95, 1.035, fbm(q * 3)); }                                                            // piel suave
                else if (k == 6) { h = fbm(q * 12); tint = lerp(0.88, 1.06, fbm(q * 2)); }                                                    // piedra
            }

            half4 frag (Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                float3 n = normalize(i.normalWS);
                float3 v = normalize(GetWorldSpaceViewDir(i.positionWS));
                half3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb * _BaseColor.rgb * i.color.rgb;

                // microdetalle: relieve con derivadas de pantalla de la altura procedural (sin tangentes ni UV)
                float h = 0.5, tint = 1;
                if (_DetailKind > 0.5)
                {
                    Detalle(i.positionOS * _DetailScale * 3.0, i.normalOS, h, tint);
                    float3 dp1 = ddx(i.positionWS), dp2 = ddy(i.positionWS);
                    float dh1 = ddx(h), dh2 = ddy(h);
                    float3 r1 = cross(dp2, n), r2 = cross(n, dp1);
                    float det = dot(dp1, r1);
                    float3 grad = sign(det) * (dh1 * r1 + dh2 * r2);
                    n = normalize(abs(det) * n - grad * _DetailStrength * 0.05);
                    albedo *= lerp(1, tint, _DetailStrength * 0.6);
                }

                Light L = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                float ndl = dot(n, L.direction);
                // luz envolvente: el paso a la sombra es suave (no dos bandas duras) y la sombra va tintada
                float wrapped = saturate((ndl + _Wrap) / (1 + _Wrap));
                float lit = wrapped * lerp(0.3, 1.0, L.shadowAttenuation);
                float band = smoothstep(_ShadeThreshold - _ShadeSoftness, _ShadeThreshold + _ShadeSoftness, lit);
                half3 shade = albedo * _ShadeColor.rgb;
                half3 col = lerp(shade, albedo, band) * lerp(half3(1,1,1), L.color, 0.65);
                // transluciencia calida en el terminador (piel, orejas, plumas)
                col += albedo * _Subsurface * 0.35 * saturate(1 - abs(ndl * 2 - 0.15)) * half3(1, 0.55, 0.45) * L.shadowAttenuation;

                // ambiente del cielo, rebote y oclusion
                half3 amb = SampleSH(n);
                col += albedo * amb * 0.28 + albedo * saturate(n.y) * 0.035;

                // especular GGX con la suavidad del material (mas los materiales "brillantes" de antes)
                float smooth = saturate(max(_Smoothness * 0.85, _SpecStrength > 0 ? 0.8 : 0));
                float rough = max(0.04, 1 - smooth); float a2 = rough * rough * rough * rough;
                float3 hv = normalize(L.direction + v);
                float nh = saturate(dot(n, hv)), nv = saturate(dot(n, v));
                float d = nh * nh * (a2 - 1) + 1; float ggx = a2 / (PI * d * d + 1e-5);
                float F = 0.04 + 0.96 * pow(1 - nv, 5);
                float spec = ggx * (0.04 + 0.2 * smooth) * saturate(ndl) * L.shadowAttenuation;
                col += L.color * min(spec, 4) * (0.6 + 1.4 * _SpecStrength);
                // reflejo del entorno (suave) y borde de luz
                half3 refl = GlossyEnvironmentReflection(reflect(-v, n), rough, 1);
                col += refl * F * smooth * 0.35;
                float rim = pow(1.0 - nv, 3.0) * (0.35 + 0.65 * band);
                col += _RimColor.rgb * rim * _RimStrength;

                // luces adicionales (farolas, focos)
                #if defined(_ADDITIONAL_LIGHTS) || defined(_FORWARD_PLUS)
                InputData inputData = (InputData)0;
                inputData.positionWS = i.positionWS; inputData.normalWS = n;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                uint cnt = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(cnt)
                    Light al = GetAdditionalLight(lightIndex, i.positionWS, half4(1,1,1,1));
                    col += albedo * al.color * al.distanceAttenuation * al.shadowAttenuation * saturate((dot(n, al.direction) + 0.3) / 1.3);
                LIGHT_LOOP_END
                #endif

                #if defined(_SCREEN_SPACE_OCCLUSION)
                    AmbientOcclusionFactor ao = GetScreenSpaceAmbientOcclusion(GetNormalizedScreenSpaceUV(i.positionCS));
                    col *= lerp(1.0, ao.indirectAmbientOcclusion, 0.85);
                #endif
                col += _EmissionColor.rgb;
                col = MixFog(col, ComputeFogFactor(TransformWorldToHClip(i.positionWS).z));
                return half4(col, 1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
    FallBack "Universal Render Pipeline/Lit"
}
