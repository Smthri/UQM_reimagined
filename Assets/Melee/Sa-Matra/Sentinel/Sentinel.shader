Shader "UQM/Melee/Sa-Matra/Sentinel"
{
    Properties
    {
        _Period("Vane cycle (seconds)", Range(.1,2)) = .5
        _Intensity("Coil brightness", Range(0,3)) = 1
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
                float _Period, _Intensity;
            CBUFFER_END

            struct Varyings
            {
                float4 pos : SV_POSITION;
                half4 paint : COLOR;
                half3 normal : TEXCOORD0;
                float2 control : TEXCOORD1;
                float2 local : TEXCOORD2;
            };

            // Six original poses, two battle ticks each. The vanes advance
            // one sector while the highlight makes a complete revolution.
            float Phase() { return TWO_PI*(_Flight.x < 0 ? _Time.y : _Flight.x)/_Period; }
            float Charge() { return 1-smoothstep(0,.56,_Flight.y); }

            Varyings Vert(float3 p:POSITION, float3 n:NORMAL, half4 paint:COLOR, float2 control:TEXCOORD0)
            {
                Varyings o;
                float phase = Phase();
                float bank = control.x;
                if (bank == 1 || bank == 2)
                {
                    float s,c;
                    sincos(phase*(bank == 1 ? 1.0/6 : -1.0/9),s,c);
                    float2x2 spin = float2x2(c,-s,s,c);
                    p.xy = mul(spin,p.xy);
                    n.xy = mul(spin,n.xy);
                    if (bank == 1)
                        p.xy *= 1 + .019*sin(phase) - .043*(1-Charge());
                }
                if (bank == 3) p.xy *= .69+Charge()*(.31+.045*sin(phase));
                o.pos = TransformObjectToHClip(p);
                o.normal = TransformObjectToWorldNormal(n);
                o.paint = paint;
                o.control = control;
                o.local = p.xy;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float phase = Phase();
                float2 ray = float2(cos(phase),sin(phase));
                float r = length(i.local);
                float glint = pow(saturate(dot(i.local,ray)/max(.01,r)),8);
                float charge = Charge();
                half3 n = normalize(i.normal);
                half diffuse = saturate(dot(n,normalize(half3(-4,6,-7))));
                half bounce = saturate(dot(n,normalize(half3(2,-3,-1))));
                half spec = pow(saturate(dot(n,normalize(half3(-.3,.4,-1)))),36);
                half rim = pow(saturate(1-abs(n.z)),2);
                half3 color = i.paint.rgb * (half3(.09,.13,.18) + .58*diffuse + bounce*half3(.1,.31,.42));
                color += spec*i.paint.a*half3(.77,1,.94);
                half power = i.control.y*_Intensity*(.77+.24*sin(phase-5*r)+.91*glint);
                color += i.paint.rgb*power;
                color += half3(.06,.86,.28)*rim*(.28+glint);
                color += half3(.36,1,.47)*glint*smoothstep(.46,.95,r)*.56;
                if (i.control.x == 3)
                {
                    float d = length(i.local - .07*ray);
                    color = lerp(half3(.03,.84,.25),half3(1.65,2.1,1.38),1-smoothstep(.04,.24,d));
                }
                // Discharged Sentinels retain their dark, solid armor and
                // relight from the central lens as the next strike charges.
                color *= lerp(half3(.13,.18,.24),1,smoothstep(r*.58,.42+r*.58,charge));
                color += half3(.86,1.8,1.1)*smoothstep(.81,1,_Flight.y);
                return half4(color,1);
            }
            ENDHLSL
        }
    }
}
