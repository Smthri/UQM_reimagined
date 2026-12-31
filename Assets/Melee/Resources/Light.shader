Shader "UQM/Melee/Light"
{
    Properties
    {
        [NoScaleOffset] _Explosion("Explosion frames", 2D) = "black" {}
        [NoScaleOffset] _Phoenix("Fury silhouette", 2D) = "black" {}
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" }
        Pass
        {
            // Fireballs cover the wreck. Lights add to the scene with zero alpha.
            Blend One OneMinusSrcAlpha
            ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_Explosion);
            SAMPLER(sampler_Explosion);
            TEXTURE2D(_Phoenix);
            SAMPLER(sampler_Phoenix);
            struct Vertex { float4 p:SV_POSITION; float3 uv:TEXCOORD0; half4 color:COLOR; };
            Vertex Vert(float3 p:POSITION, float3 uv:TEXCOORD0, half4 c:COLOR)
            {
                Vertex v;
                v.p=TransformObjectToHClip(p);
                v.color=c;
                v.uv=uv;
                return v;
            }
            half4 Frag(Vertex v):SV_Target
            {
                if (v.uv.z==33)
                {
                    half mask=SAMPLE_TEXTURE2D_LOD(_Phoenix,sampler_Phoenix,v.uv.xy*.5+.5,0).a;
                    half opacity=mask*v.color.a;
                    return half4(v.color.rgb*opacity,opacity);
                }
                if (v.uv.z==32)
                {
                    // Afterburner. White shock diamonds inside a tapering ion trail.
                    float t=v.uv.y*.5+.5;
                    float x=abs(v.uv.x)/(1-.88*t);
                    float diamonds=abs(frac(t*5.5)-.5);
                    float core=saturate(1-3*x-1.6*diamonds);
                    float plume=saturate(1-x);
                    float3 light=v.color.rgb*plume*plume+core*core*3;
                    return half4(light*(1-t)*(1-t)*v.color.a*2,0);
                }
                if (v.uv.z < -1.5)
                {
                    float frame=round(-v.uv.z-2);
                    float2 cell=float2(fmod(frame,3),2-floor(frame/3));
                    float2 uv=(cell+v.uv.xy*.5+.5)/3;
                    half4 fire=SAMPLE_TEXTURE2D_LOD(_Explosion,sampler_Explosion,uv,0);
                    return half4(fire.rgb*fire.a,fire.a);
                }
                float d=length(v.uv.xy);
                float a=v.uv.z==0 ? 1 : (v.uv.z<0 ? pow(saturate(1-d),2) :
                    saturate(1-abs(1-d)*v.uv.z));
                return half4(v.color.rgb*(2.2*v.color.a*a),0);
            }
            ENDHLSL
        }
    }
}
