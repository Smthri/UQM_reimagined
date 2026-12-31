Shader "UQM/Title/Detonation"
{
    Properties
    {
        [NoScaleOffset] _Cabin("Escape pod window", 2D) = "black" {}
        [PerRendererData] _Seconds("Time since the cut inside", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+100" }
        Pass
        {
            Cull Off ZWrite Off ZTest Always
            Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_Cabin);
            SAMPLER(sampler_Cabin);
            CBUFFER_START(UnityPerMaterial)
                float _Seconds;
            CBUFFER_END

            struct Screen { float4 position : SV_POSITION; float2 uv : TEXCOORD0; };
            Screen Vert(float3 p : POSITION)
            {
                Screen o;
                o.position = float4(p.xy*2,.5,1);
                o.uv = p.xy+.5;
                #if UNITY_UV_STARTS_AT_TOP
                    if (_ProjectionParams.x < 0) o.uv.y = 1-o.uv.y;
                #endif
                return o;
            }

            // Clockwise from the top segment, then the centre bar.
            float Digit(float2 p, int value)
            {
                static const int mask[10] = {63,6,91,79,102,109,125,7,127,111};
                int bars = mask[value];
                int h = abs(p.y)<14 ? 64 : (p.y>0 ? 1 : 8);
                int v = p.x>0 ? (p.y>0 ? 2 : 4) : (p.y>0 ? 32 : 16);
                float2 a = abs(p);
                float hy = min(a.y,abs(a.y-28));
                float vx = abs(a.x-16);
                float horizontal = max(hy-3.5,a.x+hy-14.8);
                float vertical = max(vx-3.5,abs(a.y-14)+vx-13);
                float d = min((bars&h) ? horizontal : 99, (bars&v) ? vertical : 99);
                return saturate(.6-d) + .24*exp2(-.42*max(d,0));
            }

            float4 Clock(float2 p)
            {
                int ticks = max(0,100-(int)floor(10*_Seconds+.0001));
                float3 color = ticks>10 ? float3(.04,1,.14) : float3(1,.018,.006);
                float light = Digit(p+float2(56,0),ticks/100) +
                              Digit(p+float2(7,0),ticks/10%10) +
                              Digit(p-float2(56,0),ticks%10);
                light += saturate(5-length(p-float2(24,-26)));
                float2 d = abs(p);
                float edge = max(max(d.x-96,d.y-43),d.x+d.y-130);
                float alpha = .86*saturate(.5-edge);
                float3 frame = float3(.008,.023,.045) + color*.12*saturate(1-abs(edge+2));
                frame += color*(.017+.025*exp2(-.06*d.y));
                return float4(frame*alpha+light*color,alpha);
            }

            float Hash(float2 p)
            {
                float3 h = frac(p.xyx*float3(.1031,.103,.0973));
                h += dot(h,h.yzx+33.33);
                return frac((h.x+h.y)*h.z);
            }

            float Turbulence(float2 p)
            {
                float2 q = floor(p), f = frac(p);
                f = f*f*(3-2*f);
                return lerp(lerp(Hash(q),Hash(q+float2(1,0)),f.x),
                            lerp(Hash(q+float2(0,1)),Hash(q+1),f.x),f.y);
            }

            float4 Blast(float2 p)
            {
                // The small red spark in victory2 turns into a whiteout in
                // under a second. Expand the same billows with the front.
                float t = saturate((_Seconds-12.34)/.65);
                float radius = 5 + 1110*t*t*t;
                float2 q = p/radius;
                float r = length(q);
                float flash = smoothstep(12.89,13.03,_Seconds);
                float rays = atan2(q.y,q.x);
                float streak = pow(abs(cos(29*rays+5*sin(rays*17))),12);
                float corona = exp2(-r*2.2)*(.85+streak*.64);
                float ripple = saturate(1-abs(length(q*float2(.58,1.55))-1.19)*17);
                float3 glow = float3(1,.19,.013)*(corona+ripple*t);
                glow += float3(1,.32,.03)*exp2(-abs(p.y)*.17-abs(p.x)/(64+radius));
                float heat = 1-r;
                if (r < 1.6)
                {
                    float2 uv = q*3.5+t;
                    float f = .55*Turbulence(uv)+.27*Turbulence(uv*2.72)+
                              .13*Turbulence(uv*7.7)+.05*Turbulence(uv*18);
                    heat += (f-.5)*.76 + streak*.06;
                }
                heat = floor(heat*36)/36;
                float3 fire = lerp(float3(.63,.005,.002),float3(1,.085,.002),smoothstep(-.09,.11,heat));
                fire = lerp(fire,float3(1,.81,.018),smoothstep(.1,.41,heat));
                fire = lerp(fire,1,smoothstep(.43,.71,heat));
                float alpha = smoothstep(-.17,.01,heat);
                float ignition = smoothstep(11.98,12.38,_Seconds);
                return lerp(float4(glow+fire*alpha,alpha)*ignition,1,flash);
            }

            half4 Frag(Screen i) : SV_Target
            {
                float2 p = (i.uv-.5)*float2(1600,1000);
                float2 cell = floor(p*.5)*2+1;
                float4 space = 0;
                if (_Seconds > 11.98) space = Blast(cell);
                float2 clockPos = p+float2(0,347);
                if (abs(clockPos.x)<100 && abs(clockPos.y)<45)
                {
                    float4 timer = Clock(clockPos)*(1-smoothstep(12.77,12.92,_Seconds));
                    space = timer+space*(1-timer.a);
                }
                float4 cabin = SAMPLE_TEXTURE2D(_Cabin,sampler_Cabin,i.uv);
                cabin.a = smoothstep(.1,.9,cabin.a);
                if (_Seconds>12.45)
                {
                    float exposure = smoothstep(12.45,13.03,_Seconds);
                    float2 ray = normalize(p)*float2(1./1600,1./1000);
                    float rim = 1-SAMPLE_TEXTURE2D(_Cabin,sampler_Cabin,i.uv-ray*9).a;
                    cabin.rgb *= 1+float3(3,1.1,.32)*exposure;
                    cabin.rgb += float3(1,.61,.21)*exposure*(.065+rim*1.7);
                }
                return half4(cabin.rgb*cabin.a,cabin.a)+space*(1-cabin.a);
            }
            ENDHLSL
        }
    }
}
