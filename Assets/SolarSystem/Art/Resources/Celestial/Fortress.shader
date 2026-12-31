Shader "UQM/Solar System/Fortress"
{
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Varyings
            {
                float4 pos : SV_POSITION;
                half4 paint : COLOR;
                half3 normal : TEXCOORD0;
            };

            Varyings Vert(float3 position : POSITION, float3 normal : NORMAL, float4 paint : COLOR)
            {
                Varyings o;
                o.pos = TransformObjectToHClip(position);
                o.normal = TransformObjectToWorldNormal(normal);
                o.paint = paint;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half3 n = normalize(i.normal);
                half key = saturate(dot(n, normalize(half3(-5,4,-3))));
                half rim = saturate(dot(n, normalize(half3(2,-4,-1))));
                half3 light = half3(.21,.26,.39) + key + half3(.29,.52,.97)*rim;
                half lamps = 1.5 + .35*sin(_Time.y*4);
                return half4(i.paint.rgb * lerp(lamps, light, i.paint.a), 1);
            }
            ENDHLSL
        }
    }
}
