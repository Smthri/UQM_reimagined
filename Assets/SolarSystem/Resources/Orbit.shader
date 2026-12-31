Shader "UQM/Solar System/Orbit"
{
    Properties
    {
        _Color ("Orbit", Color) = (1,1,1,1)
        _Visibility ("Visibility", Range(0,1)) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-100" "RenderType"="Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            Cull Off ZWrite Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
                float _Visibility;
            CBUFFER_END
            struct Varyings { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings Vert(float3 pos : POSITION)
            {
                Varyings o;
                o.pos = TransformObjectToHClip(pos);
                o.uv = pos.xy * 2.08;
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                // Measure distance in screen pixels even on the steep parts of an ellipse.
                float d = length(i.uv) - 1;
                float pixels = abs(d) / max(length(float2(ddx(d), ddy(d))), 1e-7);
                float mask = saturate(1.24 - pixels) + .14 * saturate(1 - pixels / 4);
                return half4(_Color.rgb, _Visibility * _Color.a * mask);
            }
            ENDHLSL
        }
    }
}
