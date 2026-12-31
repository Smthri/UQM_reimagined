Shader "UQM/Melee/Sa-Matra/Comet"
{
    Properties
    {
        _Rate("Flow rate", Range(.1,3)) = 1
        _Intensity("Heat", Range(.25,2)) = 1
        [PerRendererData] _Flight("Age, cooldown, travel, curvature", Vector) = (-1,0,100,0)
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
            CBUFFER_START(UnityPerMaterial)
                float4 _Flight;
                float _Rate, _Intensity;
            CBUFFER_END
            struct Varyings
            {
                float4 pos : SV_POSITION;
                half4 paint : COLOR;
                float3 local : TEXCOORD0;
                float2 control : TEXCOORD1;
                half face : TEXCOORD2;
            };

            float Flow() { return (_Flight.x < 0 ? _Time.y : _Flight.x)*_Rate; }

            Varyings Vert(float3 p:POSITION, float3 n:NORMAL, half4 paint:COLOR, float2 control:TEXCOORD0)
            {
                Varyings o;
                float t = Flow();
                float part = floor(control.x);
                float seed = frac(control.x);
                float angle = t*4;
                if (part == 1)
                {
                    // Hot loops lifting clear of the head.
                    float lift = sin(seed*43+p.y*4+17*t);
                    p.xz *= 1+.08*lift;
                    angle += .23*lift;
                }
                else if (part == 2)
                {
                    float crest = sin(16*t+seed*37+4*p.y);
                    angle = -t*5+.46*crest;
                    p.xz *= 1+.21*crest;
                    p.y *= 1+.12*sin(seed*54+t*12);
                }
                else if (part == 3)
                {
                    // Each ember's initial center is encoded in its phase.
                    // Translate all of its vertices together on every loop.
                    float life = frac(seed+t*(2.1+.5*sin(seed*39)));
                    p.y += 6.5*(seed-life);
                    p.xz *= .8+.42*sin(PI*life);
                    angle = seed*37+.48*sin(t*11+seed*19);
                }
                float s,c;
                sincos(angle,s,c);
                float2x2 spin = float2x2(c,-s,s,c);
                p.xz = mul(spin,p.xz);
                n.xz = mul(spin,n.xz);
                float d = max(0,-p.y);
                p.xz *= smoothstep(0,.76,_Flight.z+1-d);
                p.x += d*(.062*sin(17*t-3*d)+.023*sin(26*t-5*d));
                o.local = p;
                p.x -= .5*d*d*clamp(_Flight.w,-.1,.1);
                o.pos = TransformObjectToHClip(p);
                o.paint = paint;
                o.control = control;
                o.face = saturate(-n.z);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float t = Flow();
                float d = max(0,-i.local.y);
                clip(_Flight.z+1-d);
                float part = floor(i.control.x);
                // Quantize the moving convection bands in object space.
                float3 p = floor(i.local*36)/36;
                float eddy = sin(p.y*11+t*25+2*sin(p.x*9-p.z*6+t*8));
                float heat = .5+.28*eddy+.22*sin(14*p.x+9*p.z+6*p.y+t*16);
                half3 color = i.paint.rgb*(.32+.64*i.control.y)*(.48+.52*i.face+.26*heat);
                if (part == 0)
                {
                    float r = length(p.xy*float2(1, .85));
                    float center = 1-smoothstep(.22,.98,r+.23*(.5-heat));
                    color = lerp(half3(1,.14,.002),half3(1.6,1.18,.018),saturate(2.1*center));
                    color += half3(.22,.28,1)*center*center;
                }
                else if (part == 3)
                {
                    color = lerp(half3(1.8,.89,.08),half3(.6,.024,.001),saturate(d/5.5));
                }
                else
                {
                    color += half3(.64,.24,.01)*heat*heat*saturate(1-d*.32);
                }
                color *= 1-.88*smoothstep(3.2,6.4,d);
                color += half3(1,.76,.36)*smoothstep(.45,1,_Flight.y)*saturate(1-d*.43);
                return half4(color*_Intensity,1);
            }
            ENDHLSL
        }
    }
}
