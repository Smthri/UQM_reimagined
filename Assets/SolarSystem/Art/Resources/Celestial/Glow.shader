Shader "UQM/Solar System/Glow"
{
    Properties
    {
        [PerRendererData] _Tint("Light color", Vector) = (1,1,1,0)
        [PerRendererData] _Span("Width in diameters", Float) = 4.8
        [PerRendererData] _Shield("Shielded", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            ZWrite Off
            Blend One One
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Tint;
                float _Span, _Shield;
            CBUFFER_END

            struct Varyings
            {
                float4 pos : SV_POSITION;
                float2 offset : TEXCOORD0;
            };

            Varyings Vert(float3 position : POSITION, float2 uv : TEXCOORD0)
            {
                Varyings o;
                o.pos = TransformObjectToHClip(position);
                o.offset = (uv*2-1)*_Span;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float d = max(0, length(i.offset) - 1);
                float f;
                if (_Shield > 0)
                {
                    f = .84*exp2(-d*14) + .44*exp2(-abs(d-.09)*40);
                }
                else
                {
                    float a = atan2(i.offset.y,i.offset.x);
                    float rays = .7 + .18*sin(13*a+_Time.y) + .12*sin(34*a - _Time.y);
                    f = exp2(-10*d) + .45*rays*exp2(-2.7*d/rays) + .125*exp2(-1.35*d);
                }
                f *= 1 - smoothstep(_Span*.84, _Span, d+1);
                return half4(_Tint.rgb*f, 0);
            }
            ENDHLSL
        }
    }
}
