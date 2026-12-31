Shader "UQM/Solar System/Sa-Matra"
{
    Properties
    {
        [Toggle(_GENERATOR)] _Generator("Shield generator", Float) = 0
        [PerRendererData] _Drive("Charge, cycles/sec, phase, impact time", Vector) = (1,2.4,0,-1)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma shader_feature_local _GENERATOR
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Drive;
                float _Generator;
            CBUFFER_END

            struct Varyings
            {
                float4 pos : SV_POSITION;
                half4 paint : COLOR;
                half3 normal : TEXCOORD0;
                float2 control : TEXCOORD1;
                float2 local : TEXCOORD2;
            };

            Varyings Vert(float3 p : POSITION, float3 n : NORMAL, half4 paint : COLOR, float2 control : TEXCOORD0)
            {
                Varyings o;
                #if defined(_GENERATOR)
                // Six identical vanes. Advance one vane per loop without turning
                // the support strut or any of the fifteen stationary HP lights.
                if (control.x < -.5)
                {
                    float angle = frac(_Time.y*_Drive.y + _Drive.z) * (PI/3);
                    float s, c;
                    sincos(angle,s,c);
                    float2x2 turn = float2x2(c,-s,s,c);
                    p.xy = mul(turn,p.xy);
                    n.xy = mul(turn,n.xy);
                }
                #endif
                o.pos = TransformObjectToHClip(p);
                o.normal = TransformObjectToWorldNormal(n);
                o.paint = paint;
                o.control = control;
                o.local = p.xy;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half3 n = normalize(i.normal);
                half key = saturate(dot(n, normalize(half3(-5,6,-7))));
                half bounce = saturate(dot(n, normalize(half3(3,-6,-3))));
                half rim = saturate(dot(n, normalize(half3(2,6,2))));
                half spec = pow(saturate(dot(n,normalize(half3(-.32,.38,-1)))),32);
                #if !defined(_GENERATOR)
                key *= 1-.90*i.control.x;
                spec *= 1-i.control.x;
                #endif
                half3 light = half3(.11,.11,.19) + key*half3(.98,1,1.08) +
                    bounce*half3(.35,.21,.7) + rim*half3(.14,.94,1.45);
                half3 surface = i.paint.rgb * light + spec * i.paint.a * (.16 + i.paint.rgb);
                half3 lamp = i.paint.rgb * i.control.y;
                #if defined(_GENERATOR)
                float charge = _Drive.x;
                float cycle = frac(_Time.y*_Drive.y + _Drive.z);
                float pulse = .5 + .5*cos(TWO_PI*cycle);
                float flash = saturate(1 - (_Time.y-_Drive.w)/.17);
                float r = length(i.local)*(1600.0/54.0);
                float live = step(.0001,charge);
                float cell = step(.5,i.control.x);
                float powered = live * step(i.control.x,15*charge+.01);
                // Unlit inlays expose graphite. The remaining cells stay bright
                // even when the central lens has only a single HP left.
                float energy = lerp(.08+.92*charge*charge,1,cell);
                if (i.control.y>0)
                {
                    surface = lerp(half3(.012,.009,.021),surface,energy*powered);
                    surface += lamp*energy*powered*(.9+.6*pulse);
                }
                float center = saturate(1-r*1.45);
                surface += half3(1,.018,.005)*center*center*charge*(.6+.65*pulse);
                // A hot spot travels around the rotating iris. It stays clear
                // of the stationary HP ring at the outside of the lens.
                if (i.control.x < -.5)
                {
                    float2 sweep = float2(cos(TWO_PI*cycle),sin(TWO_PI*cycle));
                    float glint = pow(saturate(dot(normalize(i.local),sweep)),6);
                    surface += half3(1.6,.48,.13)*glint*energy*live;
                }
                surface += half3(.16,.002,.002)*charge*(1-cell)*saturate(1-abs(r-.86)*1.6);
                surface = lerp(surface*.18 + half3(.01,.008,.014),surface,live);
                float shock = saturate(1-abs(r-(1-flash)*1.12)*5);
                surface += half3(2.7,1.6,1.2)*flash*(.75*flash+shock)*(1-smoothstep(.7,1.12,r));
                #else
                surface += lamp * (1+.085*sin(5*_Time.y));
                #endif
                return half4(surface,1);
            }
            ENDHLSL
        }
    }
}
