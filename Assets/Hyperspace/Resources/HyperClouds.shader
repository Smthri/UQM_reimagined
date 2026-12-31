Shader "UQM/Hyperspace/Clouds"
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
            #pragma multi_compile_local _ QUASISPACE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4 _Origin, _Course;
            struct Vertex { float4 pos:SV_POSITION; float2 world:TEXCOORD0; };
            Vertex Vert(float3 p:POSITION)
            {
                Vertex v;
                v.pos = TransformObjectToHClip(p);
                v.world = TransformObjectToWorld(p).xy;
                return v;
            }
            float2 Hash(float2 p)
            {
                float3 a = frac(p.xyx*float3(.1031,.1030,.0973));
                a += dot(a, a.yzx+33.33);
                return frac((a.xx+a.yz)*a.zy);
            }
            float Fog(float2 p)
            {
                float2 k=floor(p), f=frac(p);
                f=f*f*(3-2*f);
                return lerp(lerp(Hash(k).x,Hash(k+float2(1,0)).x,f.x),
                            lerp(Hash(k+float2(0,1)).x,Hash(k+1).x,f.x),f.y);
            }
            float Dust(float2 p, float cell)
            {
                float2 h = Hash(floor(p/cell));
                float2 d = abs(frac(p/cell)-.1-.8*h)*cell;
                float size = .23+.61*h.y*h.y;
                return step(max(d.x,d.y),size)*(.2+.8*h.x);
            }
            half4 Frag(Vertex v):SV_Target
            {
                float2 local = v.world-_Origin.xy;
                float2 p = (floor(local*.72)+.5)/.72;
                // Parallax against the dust keeps motion legible far from a star.
                float2 q = (p+_Origin.xy*.31)/124;
                #if defined(QUASISPACE)
                q = float2(.84*q.x-.56*q.y,.35*q.x+q.y);
                #else
                q.y = q.y*1.25 + .48*q.x;
                #endif
                float t = _Time.y*.022;
                q += float2(Fog(q*.63+t),1.9*Fog(q*.75-t));
                float cloud = .54*Fog(q)+.25*Fog(q*2.1+t)+.13*Fog(q*4.6)+.08*Fog(q*10.4);
                float vein = 1-abs(2*cloud-1);
                #if defined(QUASISPACE)
                // Thin folds of lime light in deeper blue-green clouds.
                float layer = Fog(q*.48+7);
                float fold = .5+.5*cos(74*cloud+layer*9+t*6);
                float3 c = float3(.001,.008,.011) + float3(.009,.13,.022)*cloud*cloud;
                c += float3(.002,.03,.046)*layer*layer;
                c += lerp(float3(.045,.138,.009),float3(.007,.17,.092),layer)
                    * pow(saturate(vein),6)*(.3+.7*fold*fold);
                c += float3(.24,.66,.37)*Dust(local+_Origin.xy*.54,22);
                c += float3(.72,1,.68)*Dust(v.world,45);
                float3 tick = float3(.09,.19,.13);
                #else
                float3 c = lerp(float3(.012,.0015,.011),float3(.22,.005,.014),cloud*cloud);
                c += float3(.12,.005,.009)*pow(vein,8);
                c += float3(.035,.009,.045)*Fog(q*.46+3);
                c += float3(.53,.19,.19)*Dust(local+_Origin.xy*.54,22);
                c += float3(1,.59,.44)*Dust(v.world,45);
                float3 tick = float3(.24,.085,.095);
                #endif
                // Interrupted coordinate fiducials every ten map units.
                float2 d = abs(frac(v.world/100+.5)-.5)*100;
                float mark = step(min(d.x,d.y),.38)*step(max(d.x,d.y),3.5);
                c += tick*mark;
                if (any(v.world<0) || any(v.world>9999)) c*=.18;
                float along = dot(local,_Course.xy);
                float side = abs(dot(local,float2(-_Course.y,_Course.x)));
                float dots = step(frac((along-_Time.y*9)/10),.58);
                float route = step(26,along)*step(along,_Course.z-15)*dots*saturate(1.2-side);
                c = lerp(c,float3(.35,1,1),route);
                return half4(c,1);
            }
            ENDHLSL
        }
    }
}
