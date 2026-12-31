Shader "UQM/Planet Surface/Lightning"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Blend One OneMinusSrcAlpha
            ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Varyings { float4 position : SV_POSITION; float4 segment : TEXCOORD0; };
            Varyings Vert(float3 vertex : POSITION, float4 segment : TEXCOORD0)
            {
                Varyings o;
                o.position = TransformObjectToHClip(vertex);
                o.segment = segment;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                // Sample at the nearest pixel of the contact sprite's grid.
                // A small minimum width keeps the weakest forks continuous.
                float2 p = i.segment.xy;
                float2 dx = ddx(p), dy = ddy(p);
                float pitch = max(1, round(.054 / max(.0001,length(dx))));
                float2 snap = (.5 - frac(i.position.xy / pitch)) * pitch;
                p += dx*snap.x + dy*snap.y;
                p.x -= clamp(p.x,0,i.segment.z);
                float power = i.segment.w;
                float r = length(p) / (.039 + .33*power);
                half core = 1 - smoothstep(.10,.20,r);
                half corona = 1 - smoothstep(.16,.40,r);
                half haze = pow(1-saturate(r*.54),3);
                half3 color = half3(.066,.085,.80)*haze + half3(.036,.44,.69)*corona
                            + half3(.96,1,1)*core;
                half opacity = saturate(.18*haze+.51*corona+.42*core);
                return half4(color,opacity)*saturate(power*2.45);
            }
            ENDHLSL
        }
    }
}
