Shader "UQM/Melee/Sa-Matra/Projectile Field"
{
    Properties
    {
        [Toggle(_REPULSOR)] _Repulsor("Sentinel discharge", Float) = 0
        _Brightness("Brightness", Range(0,3)) = 1
        [PerRendererData] _Flight("Age, cooldown, travel, curvature", Vector) = (-1,0,100,0)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            Blend One One
            ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma target 3.0
            #pragma shader_feature_local _REPULSOR
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Flight;
                float _Repulsor, _Brightness;
            CBUFFER_END
            struct Varyings { float4 pos:SV_POSITION; float2 local:TEXCOORD0; };
            Varyings Vert(float3 p:POSITION)
            {
                Varyings o;
                o.pos = TransformObjectToHClip(p);
                #if defined(_REPULSOR)
                    o.local = p.xy*7;
                #else
                    o.local = p.xy*float2(7,10)-float2(0,2);
                #endif
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 p = i.local;
                float r = length(p);
                float t = _Flight.x < 0 ? _Time.y : _Flight.x;
                float age = 1-_Flight.y;
                float halo = saturate(1-r/2.95);
                float3 glow;
                #if defined(_REPULSOR)
                    float a = atan2(p.y,p.x+1e-6);
                    float corona = 1.07+.052*sin(5*a+16*t)+.036*sin(17*a-32*t)+.019*sin(41*a+24*t);
                    float edge = abs(r-corona);
                    float current = .5+.5*cos(3*a-13*t+sin(8*a+17*t));
                    float width = max(.046,.7*fwidth(r));
                    float arc = saturate(1-edge/width)*current;
                    // Let the dark grooves between vanes show through.
                    float light = .59*halo*halo*halo*smoothstep(.78,1.12,r);
                    glow = float3(.014,1,.19)*(light+.17*saturate(1-edge*5));
                    glow += float3(.47,1,.39)*arc;
                    // Keep the moving arc off until contact is live. Six
                    // short rim segments relight in sequence during recovery.
                    if (_Flight.y > 0)
                    {
                        float sector = frac(.25-a/TWO_PI)*6;
                        float lit = saturate(6*age-floor(sector));
                        float inset = smoothstep(.02,.12,min(frac(sector),1-frac(sector)));
                        float rim = saturate(1-abs(r-.98)/max(.046,width));
                        glow = .06*glow+float3(.17,.88,.21)*rim*lit*inset;
                    }
                    // A radial pulse marks the actual push.
                    float wave = saturate(age*2.13);
                    float radius = .73+2.48*(1-(1-wave)*(1-wave));
                    float ring = saturate(1-abs(r-radius)*6);
                    float rays = pow(saturate(.5+.5*sin(19*a+3*sin(7*a))),6);
                    float jets = rays*saturate(1-abs(r-radius+.4)*1.4);
                    glow += float3(.28,1,.56)*(ring+jets+2*halo*halo)*(1-wave);
                #else
                    float d = max(0,-p.y);
                    float x = p.x+.5*d*d*clamp(_Flight.w,-.1,.1);
                    float wake = saturate(1-d/6.35)*saturate(1+_Flight.z-d)*(1-smoothstep(0,.9,p.y));
                    float flare = .95+.11*sin(t*19-d*5);
                    float plume = saturate(1-abs(x)/(.2+1.54*wake))*wake;
                    float spark = saturate(1-abs(x)/(.05+.46*wake))*wake;
                    float pulse = .55+.45*cos(TWO_PI*(d-12*t));
                    glow = float3(1,.145,.006)*halo*halo*halo*.81;
                    glow += float3(1,.18,.01)*saturate(1-abs(r-.95)*3.7)*.32;
                    glow += float3(1,.061,.003)*plume*plume*.53;
                    glow += float3(1,.37,.02)*spark*pulse*.63;
                    glow *= flare;
                    glow += float3(1,.44,.04)*halo*halo*2*saturate(1-age*2);
                #endif
                return half4(glow*_Brightness,0);
            }
            ENDHLSL
        }
    }
}
