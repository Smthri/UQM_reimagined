Shader "UQM/Hyperspace/QuasiSpace Eddy"
{
    Properties
    {
        [PerRendererData] _Kind ("Exit, natural portal or home", Float) = 0
        [PerRendererData] _Phase ("Rotation offset", Float) = 0
        [PerRendererData] _Entry ("Entering portal", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            Cull Off ZWrite Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            float _Kind, _Phase, _Entry;
            struct Vertex { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            Vertex Vert(float3 p : POSITION, float2 uv : TEXCOORD0)
            {
                Vertex v;
                v.pos = TransformObjectToHClip(p);
                v.uv = uv * 2 - 1;
                return v;
            }

            float Stars(float2 p)
            {
                float3 h = frac(floor(p).xyx * float3(.1031,.1030,.0973));
                h += dot(h, h.yzx + 33.33);
                float3 star = frac((h.xxy + h.yzz) * h.zyx);
                float2 d = abs(frac(p) - .2 - .6 * star.xy);
                float light = .65 + .35 * sin(_Time.y * 2 + 16 * star.y);
                return light * star.z * exp2(-16 * (d.x+d.y));
            }

            half4 Frag(Vertex v) : SV_Target
            {
                // nav/quasispace-004 and -005 show red HyperSpace and a
                // starry TrueSpace pocket through the same thin green rim.
                bool home = _Kind > 1.5;
                float grid = home ? 87 : (_Entry ? 72 : 32);
                float2 p = (floor(v.uv * grid)+.5) / grid;
                float r = length(p);
                float a = atan2(p.y,p.x);
                float t = _Time.y + _Phase;
                float curl = .5 + .5 * cos(3*a - 15*r - t*2 + .6*sin(5*a+t));
                float rim = .66 + (home ? .006 : .016) * cos(6*a+t*2);
                float edge = r - rim;
                float3 col;
                if (home)
                {
                    col = float3(.002,.001,.012) + float3(.032,.002,.024)*curl*curl;
                    col += float3(2,.4,.52) * Stars(p * 12);
                    col += float3(.29,.45,1.4) * exp2(-34 * abs(r-.287));
                }
                else
                {
                    col = float3(_Entry ? .052 : .086,.001,.009) + float3(.62,.011,.022)*curl*curl*smoothstep(.03,.56,r);
                    col += float3(2,.21,.18) * Stars(p * 5 + _Phase);
                    col += float3(.9,.105,.025) * exp2(-(_Entry ? 28 : 17) * abs(edge+.09));
                }

                float side = .6 + .4 * sin(2*a-t);
                float3 rimColor = lerp(float3(.09,.86,.28),float3(.8,1,.44),side);
                col *= 1 - smoothstep(-.035,.03,edge);
                float rimLight = _Entry ? 1.05 * exp2(-abs(edge)*36) : 1.3 * exp2(-abs(edge)*(home ? 42 : 23));
                col += rimColor * (rimLight + .26*curl*smoothstep(-.05,.02,edge));
                // Only the monthly return gate carries a second expanding wave.
                if (_Kind == 1)
                {
                    float wave = frac(t * .57);
                    col += float3(.65,1,.6)*exp2(-32*abs(edge-wave*.26))*(1-wave);
                }
                return half4(col, 1 - smoothstep(.03,.31,edge));
            }
            ENDHLSL
        }
    }
}
