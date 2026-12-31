Shader "UQM/Hyperspace/Quasi Portal"
{
    Properties
    {
        [PerRendererData] _Entry ("Entering portal", Float) = 0
    }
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
            float _Entry;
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
                float grid = _Entry ? 72 : 30;
                float2 p = (floor(v.uv*grid)+.5)/grid;
                float a = atan2(p.y,p.x);
                float r = length(p);
                float swirl = .5 + .5*cos(4*a+19*r+_Time.y*3);
                float rim = .6+.025*cos(a*5+_Time.y*2);
                float ring = saturate(1-abs(r-rim)*(_Entry ? 18 : 10));
                float3 c = _Entry ? float3(.001,.008,.014) : float3(.001,.016,.022);
                float strands = swirl*swirl*smoothstep(.1,.55,r);
                if (_Entry) strands *= .36 + .64*smoothstep(.84,.97,swirl);
                c += float3(.04,.7,.25)*strands;
                c += ring*(_Entry ? float3(.22,.86,.5) : float3(.5,1,.75));
                return half4(c,1-smoothstep(.6,.98,r));
            }
            ENDHLSL
        }
    }
}
