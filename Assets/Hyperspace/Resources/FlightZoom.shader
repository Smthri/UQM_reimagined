Shader "UQM/Hyperspace/Flight Zoom"
{
    Properties
    {
        [PerRendererData] _MainTex ("Departure", 2D) = "white" {}
        _Zoom ("Aspect, opening, direction", Vector) = (1, 0, 1, 0)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Cull Off ZWrite Off ZTest Always
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            float4 _MainTex_TexelSize;
            float4 _Zoom;
            struct Vertex { float4 position : SV_POSITION; float2 uv : TEXCOORD0; };
            Vertex Vert(float3 p : POSITION, float2 uv : TEXCOORD0)
            {
                Vertex o;
                o.position = TransformObjectToHClip(p);
                o.uv = uv;
                return o;
            }

            half4 Frag(Vertex i) : SV_Target
            {
                // Open the star or portal from its centre. On the way back
                // contract the old view into the exit in HyperSpace.
                float2 p = i.uv - .5;
                float2 aspect = float2(_Zoom.x, 1);
                float t = _Zoom.y;
                bool inward = _Zoom.z > 0;
                float radius = (inward ? t : 1 - t) * .5 * length(aspect);
                float edge = (length(p * aspect) - radius) * _Zoom.z;
                clip(edge);

                // Carry the portal rim outwards with the opening. On exit
                // keep the edges inside the captured view.
                float scale = sqrt(1 + 100 * radius * radius);
                float border = saturate(2 * length(p));
                float2 uv = .5 + p / (inward ? scale : 1 - .88 * t * (1 - border));
                if (inward)
                {
                    // Keep texel centres sharp and filter the boundaries over
                    // one screen pixel so the moving rim doesn't shimmer.
                    float2 texel = uv * _MainTex_TexelSize.zw;
                    float2 centre = floor(texel) + .5;
                    float2 delta = texel - centre;
                    float2 blend = max(0, .5 - (.5 - abs(delta)) * scale);
                    uv = (centre + sign(delta) * blend) / _MainTex_TexelSize.zw;
                }
                half3 sky = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv).rgb;
                half3 rim = (inward ? .035 + .22 * sky : .15 + sky) * exp2(-edge * 160) * saturate(t * 24);
                return half4(sky + rim, 1);
            }
            ENDHLSL
        }
    }
}
