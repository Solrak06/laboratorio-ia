// Contorno de tinta (casco invertido) con grosor constante en pantalla.
Shader "Laboratorio/Outline"
{
    Properties
    {
        _OutlineColor ("Color del contorno", Color) = (0.17, 0.13, 0.11, 1)
        _Width ("Grosor (fraccion de pantalla)", Range(0, 0.02)) = 0.0028
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry+10" }
        Pass
        {
            Name "Outline"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Front
            ZWrite On
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _OutlineColor; float _Width;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float fogFactor : TEXCOORD0; };
            Varyings vert (Attributes i)
            {
                Varyings o; UNITY_SETUP_INSTANCE_ID(i);
                float4 cs = TransformObjectToHClip(i.positionOS.xyz);
                float3 nWS = TransformObjectToWorldNormal(i.normalOS);
                float3 nCS = mul((float3x3)UNITY_MATRIX_VP, nWS);
                float2 dir = normalize(nCS.xy + 1e-5);
                float aspect = _ScreenParams.x / _ScreenParams.y;
                dir.x /= aspect;
                cs.xy += dir * _Width * cs.w * 2.0;
                o.positionCS = cs;
                o.fogFactor = ComputeFogFactor(cs.z);
                return o;
            }
            half4 frag (Varyings i) : SV_Target { return half4(MixFog(_OutlineColor.rgb, i.fogFactor), 1); }
            ENDHLSL
        }
    }
}
