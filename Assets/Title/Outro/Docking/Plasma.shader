Shader "UQM/Title/Plasma"
{
    Properties
    {
        [HDR] _Tint("Plasma", Color) = (1,.2,.02,1)
        _Jet("Taper down the thrust axis", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" }
        Pass
        {
            ZWrite Off
            Blend One One
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
                float _Jet;
            CBUFFER_END

            struct Varying
            {
                float4 pos : SV_POSITION;
                half3 view : TEXCOORD0;
                half3 normal : TEXCOORD1;
                half tail : TEXCOORD2;
            };

            Varying Vert(float3 p : POSITION, float3 n : NORMAL)
            {
                Varying o;
                o.tail = _Jet*(.5-p.y);
                p.xz *= 1-.92*o.tail;
                float3 world = TransformObjectToWorld(p);
                o.pos = TransformWorldToHClip(world);
                // Evaluate in the undeformed sphere so a long exhaust still
                // has a bright centre when the camera looks up the nozzle.
                o.view = TransformWorldToObjectDir(GetWorldSpaceViewDir(world));
                o.normal = n;
                return o;
            }

            half4 Frag(Varying i) : SV_Target
            {
                half center = saturate(dot(normalize(i.view),normalize(i.normal)));
                half pulse = .94+.06*sin(_Time.y*15-23*i.tail);
                half shine = pow(center,6)*(1-.68*i.tail)*pulse;
                half3 light = _Tint.rgb*shine + _Jet*pow(shine,3)*half3(1.6,1.3,.99);
                return half4(light,0);
            }
            ENDHLSL
        }
    }
}
