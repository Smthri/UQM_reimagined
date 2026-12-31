Shader "UQM/Title/Orbital Hull"
{
    Properties
    {
        [MainTexture][NoScaleOffset] _BaseMap("Hull atlas", 2D) = "white" {}
        _Exposure("Hull brightness", Range(0, 3)) = 1
        _LampPower("Lamp brightness", Range(0, 3)) = 1
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "OrbitalHull"
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                half _Exposure;
                half _LampPower;
            CBUFFER_END

            // The FBX exporter keeps the original repeating UVs and assigns
            // a constant atlas tile and surface finish to each polygon.
            struct Attributes
            {
                float3 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                float2 paint : TEXCOORD1; // tile, baked ambient occlusion
                float2 finish : TEXCOORD2; // metallic, roughness (negative = lamp power)
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 uvPaint : TEXCOORD0;
                half2 finish : TEXCOORD1;
                half3 normalWS : TEXCOORD2;
                half3 viewWS : TEXCOORD3;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 positionWS = TransformObjectToWorld(input.positionOS);
                output.positionCS = TransformWorldToHClip(positionWS);
                output.uvPaint = float4(input.uv, input.paint);
                output.finish = input.finish;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.viewWS = GetWorldSpaceNormalizeViewDir(positionWS);
                return output;
            }

            half3 SamplePaint(float2 uv, float index)
            {
                // Use unwrapped UV derivatives for mip selection and never
                // sample coarser than a single 64x64 tile's final mip.
                float2 dx = ddx(uv) * 64;
                float2 dy = ddy(uv) * 64;
                float footprint = max(dot(dx, dx), dot(dy, dy));
                float lod = clamp(0.5 * log2(max(1, footprint)) - 0.4, 0, 6);
                float2 tile = float2(fmod(round(index), 16), floor(round(index) / 16));
                float2 atlasUV = (tile + frac(uv)) / float2(16, 8);
                return SAMPLE_TEXTURE2D_LOD(_BaseMap, sampler_BaseMap, atlasUV, lod).rgb;
            }

            half3 Illuminate(half3 n, half3 v, half3 direction, half3 radiance,
                             half3 diffuse, half3 specular, half gloss)
            {
                half3 l = normalize(direction);
                half3 h = SafeNormalize(l + v);
                half highlight = pow(saturate(dot(n, h)), gloss);
                return radiance * saturate(dot(n, l)) * (diffuse + specular * highlight);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half3 paint = SamplePaint(input.uvPaint.xy, input.uvPaint.z);
                half roughness = input.finish.y;
                if (roughness < 0)
                    return half4(paint * (-roughness * _LampPower + 0.25), 1);

                half3 n = normalize(input.normalWS);
                half3 v = normalize(input.viewWS);
                half3 diffuse = paint * (1 - input.finish.x * 0.45);
                half3 specular = lerp(half3(0.04, 0.04, 0.04), paint, input.finish.x);
                half gloss = lerp(100, 10, roughness);
                // Reproduce the saved Earth Orbit studio rig in world space.
                // The title needs no additional lights or reflection probes.
                half3 light = paint * half3(0.12, 0.16, 0.24);
                light += Illuminate(n, v, half3(6, 7, -9), half3(0.99, 1.02, 1.05), diffuse, specular, gloss);
                light += Illuminate(n, v, half3(-8, 4, 3), half3(1.4, 0.09, 0.05), diffuse, specular, gloss);
                light += Illuminate(n, v, half3(3, -5, 6), half3(0.27, 0.58, 1.16), diffuse, specular, gloss);
                light += Illuminate(n, v, half3(-5, -4, -6), half3(0.13, 0.22, 0.34), diffuse, specular, gloss);
                return half4(light * input.uvPaint.w * _Exposure, 1);
            }
            ENDHLSL
        }
    }
}
