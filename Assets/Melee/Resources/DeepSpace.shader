Shader "UQM/Melee/Deep Space"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Background" }
        Pass
        {
            Cull Off ZWrite Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4 _Travel;
            struct Vertex { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; };
            Vertex Vert(float3 p:POSITION)
            {
                Vertex v;
                v.pos = float4(p.xy*2,0.5,1);
                v.uv = p.xy;
                #if UNITY_UV_STARTS_AT_TOP
                    if (_ProjectionParams.x < 0) v.uv.y = -v.uv.y;
                #endif
                return v;
            }
            float2 hash(float2 p)
            {
                float3 a = frac(p.xyx*float3(.1031,.1030,.0973));
                a += dot(a, a.yzx+33.33);
                return frac((a.xx+a.yz)*a.zy);
            }
            float fog(float2 p)
            {
                float2 k=floor(p), f=frac(p);
                f=f*f*(3-2*f);
                return lerp(lerp(hash(k).x,hash(k+float2(1,0)).x,f.x),
                            lerp(hash(k+float2(0,1)).x,hash(k+1).x,f.x),f.y);
            }
            float3 stars(float2 p,float cell,float scale)
            {
                p/=cell;
                float2 h=hash(floor(p));
                float rand=frac(117*h.x+73*h.y);
                float2 d=abs(frac(p)-.12-h*.76)*cell;
                float mask=step(max(d.x,d.y),scale*(.48+rand*.55));
                float power=rand*rand*rand;
                if (rand>.966)
                {
                    mask+=saturate(1-length(d)/(scale*5))*.14;
                    mask+=step(min(d.x,d.y),.45)*step(max(d.x,d.y),scale*3)*.45;
                }
                return mask*(.065+power*1.55)*lerp(float3(.39,.63,1),float3(1,.77,.59),h.x);
            }
            half4 Frag(Vertex v):SV_Target
            {
                float2 p=v.uv*float2(_ScreenParams.x/_ScreenParams.y,1)*750;
                float2 q=(floor(p*.5)*2+_Travel.xy*.025)/240;
                q.y+=q.x*.43;
                float cloud=.48*fog(q)+.26*fog(q*2.3)+.16*fog(q*5.7)+.07*fog(q*13)+.03*fog(q*31);
                float3 base=float3(.0006,.001,.004);
                base+=pow(cloud,4)*lerp(float3(.05,.012,.135),float3(.005,.1,.16),fog(q*1.2+6));
                base+=stars(p+_Travel.xy*.13,19,.68)*.46;
                base+=stars(p+_Travel.xy*.51,54,1.15);
                return half4(base,1);
            }
            ENDHLSL
        }
    }
}
