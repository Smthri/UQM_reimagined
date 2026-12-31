Shader "UQM/Title/Drive"
{
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Blend One One
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings Vert(float3 position : POSITION, float2 uv : TEXCOORD0)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(position);
                o.uv = uv;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                // Three aft nozzles. A travelling pulse keeps thrust visible
                // when the camera has caught up to the approaching flagship.
                float tail = 1 - i.uv.x;
                float radius = abs(i.uv.y * 2 - 1);
                float wave = .92 + .08 * sin(16 * _Time.y - tail * 23);
                float fuel = saturate(1 - tail / wave);
                float core = saturate(1 - radius * 3.5 / (fuel + .05));
                float halo = saturate(1 - radius);
                float3 light = float3(2.5, 1.2, .45) * core * core
                             + float3(.9, .09, .012) * halo * halo;
                return half4(light * fuel * fuel, 1);
            }
            ENDHLSL
        }
    }
}
