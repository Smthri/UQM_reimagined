Shader "UQM/Title/Crateris"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Background" }
        Pass
        {
            Cull Front ZWrite Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            // The camera sits at the centre of this sphere. Stars stay fixed
            // in space as we bank, change lenses and move away from the ship.
            struct Sky { float4 pos : SV_POSITION; float3 ray : TEXCOORD0; };
            Sky Vert(float3 p : POSITION)
            {
                Sky o;
                o.pos = TransformObjectToHClip(p);
                o.ray = TransformObjectToWorldDir(p);
                return o;
            }

            float3 RandomCell(float2 cell)
            {
                float3 p = frac(cell.xyx*float3(.1031,.103,.0973));
                p += dot(p,p.yxz+33.33);
                return frac((p.xxy+p.yxx)*p.zyx);
            }

            float Dust(float2 p)
            {
                float2 k = floor(p), f = frac(p);
                f = f*f*(3-2*f);
                return lerp(lerp(RandomCell(k).z,RandomCell(k+float2(1,0)).z,f.x),
                            lerp(RandomCell(k+float2(0,1)).z,RandomCell(k+1).z,f.x),f.y);
            }

            half3 Stars(float2 p, float size, float radius)
            {
                float2 uv = p/size;
                float3 h = RandomCell(floor(uv));
                float2 d = abs(frac(uv)-.16-.68*h.xy)*size;
                float near = min(d.x,d.y), far = max(d.x,d.y);
                float power = h.z*h.z;
                float l = saturate(.52+radius*(.7+.6*power)-far);
                if (h.z>.94)
                {
                    l += .26*exp2(-dot(d,d)*.09);
                    l += .53*saturate(1-near)*saturate(1-far/(radius*6));
                }
                half3 tint = lerp(half3(.28,.49,1),half3(1,.78,.58),h.y*h.y);
                return tint*l*(.06+power*power*1.6);
            }

            half4 Frag(Sky i) : SV_Target
            {
                float3 d = normalize(i.ray);
                float2 p = float2(atan2(d.x,d.z),asin(d.y))*1340;
                float2 uv = floor(p*.5)*.003;
                uv.y -= uv.x*.44;
                float cloud = .50*Dust(uv*.71)+.27*Dust(uv*1.6)+.14*Dust(uv*4)
                            +.06*Dust(uv*10)+.03*Dust(uv*25);
                float3 tint = lerp(float3(.072,.008,.19),float3(.003,.105,.24),Dust(uv*.38+31));
                float3 color = float3(.0006,.0008,.004)+tint*pow(cloud,5);
                color += .39*Stars(p,23,.83)+Stars(p+47,64,1.25);
                return half4(color,1);
            }
            ENDHLSL
        }
    }
}
