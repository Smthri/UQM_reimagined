Shader "UQM/Solar System/Sa-Matra Force Field"
{
    Properties
    {
        _Period("Loop in seconds", Range(.1,2)) = .5
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            ZWrite Off
            Blend One One
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Period;
            CBUFFER_END
            struct Varyings
            {
                float4 pos : SV_POSITION;
                half3 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            Varyings Vert(float3 p : POSITION, half4 paint : COLOR)
            {
                Varyings o;
                float u = p.x * (1600.0/236);
                float phase = TWO_PI*frac(_Time.y/_Period);
                // Opposing waves meet in the middle. Pin both ends to their pylons.
                float wave = sin(4*PI*u-phase) + .65*sin(7*PI*u+2*phase);
                o.uv = float2(u,p.y*(1600.0/9));
                p.y += wave*(1-u*u)*(.7+1.1*paint.g)/1600;
                o.pos = TransformObjectToHClip(p);
                o.color = paint.rgb;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float phase = frac(_Time.y/_Period);
                float d = abs(i.uv.x);
                float pulse = pow(saturate(.5+.5*cos(TWO_PI*(5*d+phase*3))),10);
                float intensity = 1-smoothstep(.4,1.1,abs(i.uv.y));
                return half4((i.color*(1.25+pulse) + half3(.13,.46,1)*pulse)*intensity,0);
            }
            ENDHLSL
        }
    }
}
