Shader "UQM/Melee/Surface"
{
    Properties
    {
        [NoScaleOffset] _BaseMap("Surface maps", 2D) = "white" {}
        [PerRendererData] _Cell("Map index", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_TexelSize;
                float _Cell;
            CBUFFER_END

            struct Varyings
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                half3 normal : TEXCOORD1;
            };

            Varyings Vert(float3 position : POSITION, float3 normal : NORMAL, float2 uv : TEXCOORD0)
            {
                Varyings output;
                output.position = TransformObjectToHClip(position);
                output.normal = TransformObjectToWorldNormal(normal);
                output.uv = uv;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                // Keep the highly minified polar texels inside the chosen world.
                float2 size = _BaseMap_TexelSize.zw / float2(4, 2);
                float2 dx = ddx(input.uv * size), dy = ddy(input.uv * size);
                float lod = min(.5 * log2(max(1, max(dot(dx, dx), dot(dy, dy)))), log2(size.y));
                float2 tile = float2(fmod(_Cell, 4), floor(_Cell / 4));
                float2 uv = (tile + clamp(input.uv, .5 / size, 1 - .5 / size)) / float2(4, 2);
                half3 albedo = SAMPLE_TEXTURE2D_LOD(_BaseMap, sampler_BaseMap, uv, lod).rgb;
                half3 n = normalize(input.normal);
                half key = saturate(dot(n, normalize(half3(5, -3, -5))));
                half fill = saturate(dot(n, normalize(half3(-6, 3, -2))));
                half3 color = albedo * (0.055 + half3(1.32,1.28,1.24)*key + half3(0.12,0.16,0.27)*fill);
                if (_Cell < 6)
                {
                    half limb = pow(1 - saturate(-n.z), 3);
                    color += (albedo * 0.6 + half3(0.08,0.14,0.21)) * limb * (0.4 + key);
                }
                return half4(color, 1);
            }
            ENDHLSL
        }
    }
}
