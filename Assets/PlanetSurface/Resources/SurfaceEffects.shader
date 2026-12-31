Shader "UQM/Planet Surface/Shadow and explosion"
{
    Properties
    {
        [NoScaleOffset] _MainTex("Explosion atlas", 2D) = "black" {}
        [PerRendererData] _Blast("Explosion", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            float _Blast, _Frame;
            struct Varyings { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings Vert(float3 p : POSITION, float2 uv : TEXCOORD0)
            {
                Varyings o;
                o.pos = TransformObjectToHClip(p);
                o.uv = uv;
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                if (_Blast < .5)
                    return half4(.003,.005,.018,.62*(1-smoothstep(.32,.48,length(i.uv-.5))));
                float2 tile = float2(fmod(_Frame,3),2-floor(_Frame/3));
                return SAMPLE_TEXTURE2D_LOD(_MainTex,sampler_MainTex,(i.uv+tile)/3,0);
            }
            ENDHLSL
        }
    }
}
