// Lava del modo «Escapa del volcan»: una malla con una celda por casilla libre del laberinto. Cada vertice lleva
// en uv2.x su distancia por los pasillos desde el origen de la lava; se ve solo donde esa distancia es menor que
// _Front (lo que ha avanzado la lava, igual que en la simulacion). Sin luz: brilla por si misma.
Shader "Laboratorio/Lava"
{
    Properties
    {
        _Front ("Avance de la lava (m)", Float) = 0
        _Hot ("Color caliente", Color) = (1, 0.78, 0.25, 1)
        _Mid ("Color", Color) = (0.95, 0.3, 0.04, 1)
        _Crust ("Costra", Color) = (0.28, 0.06, 0.03, 1)
        _Glow ("Intensidad", Range(0, 4)) = 1.25
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry+10" }
        Pass
        {
            Name "Lava"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Front; float4 _Hot; float4 _Mid; float4 _Crust; float _Glow;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float2 uv2 : TEXCOORD1; };
            struct Varyings { float4 positionCS : SV_POSITION; float dist : TEXCOORD0; float3 positionWS : TEXCOORD1; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.dist = v.uv2.x;
                return o;
            }

            float hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float noise(float2 p)
            {
                float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
                return lerp(lerp(hash(i), hash(i + float2(1, 0)), f.x), lerp(hash(i + float2(0, 1)), hash(i + float2(1, 1)), f.x), f.y);
            }

            half4 frag(Varyings i) : SV_Target
            {
                clip(_Front - i.dist);
                float t = _Time.y;
                float2 p = i.positionWS.xz;
                // corrientes lentas: ruido suave (varias escalas) desplazado por otro ruido
                float2 w = float2(noise(p * 0.9 + t * 0.15), noise(p * 0.9 - t * 0.12 + 7.3));
                float n = noise(p * 1.4 + w * 1.6 + float2(t * 0.25, t * 0.1)) * 0.65 + noise(p * 3.1 - w + float2(-t * 0.3, t * 0.2)) * 0.35;
                // vetas brillantes finas sobre la masa naranja; la parte de atras forma costra oscura
                float vena = smoothstep(0.62, 0.8, n);
                float age = saturate((_Front - i.dist) / 3.0);
                float3 c = lerp(_Mid.rgb, _Hot.rgb, vena);
                c = lerp(c, _Crust.rgb, (1 - smoothstep(0.25, 0.55, n)) * (0.25 + 0.5 * age));
                float edge = 1 - saturate((_Front - i.dist) / 0.3);
                c = lerp(c, _Hot.rgb, edge * 0.85);
                return half4(c * _Glow, 1);
            }
            ENDHLSL
        }
    }
}
