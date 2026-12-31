Shader "UQM/Hyperspace/Fleet wake"
{
    Properties { _Tint ("Fleet color", Color) = (1,1,1,1) }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            Cull Off ZWrite Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            half4 _Tint;
            struct Vertex { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; };
            Vertex Vert(float3 p:POSITION)
            {
                Vertex v;
                v.pos = TransformObjectToHClip(p);
                v.uv = p.xy*2;
                return v;
            }
            half4 Frag(Vertex v):SV_Target
            {
                float2 p = (floor(v.uv * 42)+.5)/42;
                float r = length(p);
                float a = atan2(p.y,p.x);
                float phase = a*3 - r*14 + _Time.y*4;
                float edge = .72+.025*sin(phase);
                float ring = saturate(1-abs(r-edge)*28);
                float curl = pow(saturate(.5+.5*cos(phase)),4)*smoothstep(.24,.72,r);
                half3 col = half3(.004,.001,.012) + _Tint.rgb * (ring*.84 + curl*.32);
                return half4(col, (.86 + .14*ring)*(1-smoothstep(.7,.98,r)));
            }
            ENDHLSL
        }
    }
}
