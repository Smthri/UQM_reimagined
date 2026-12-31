Shader "UQM/Title/Docking enamel"
{
    Properties
    {
        [Toggle(_POD)] _Pod("Escape pod finish",Float) = 0
        [PerRendererData] _Unlatched("Amber approach lights", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma shader_feature_local _POD
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Unlatched;
            CBUFFER_END

            struct Surface
            {
                float4 pos : SV_POSITION;
                half4 paint : COLOR;
                half3 n : TEXCOORD0;
                half3 v : TEXCOORD1;
                float2 finish : TEXCOORD2;
                float3 local : TEXCOORD3;
            };

            Surface Vert(float3 p : POSITION, float3 n : NORMAL, half4 paint : COLOR, float2 finish : TEXCOORD0)
            {
                Surface o;
                float3 world = TransformObjectToWorld(p);
                o.pos = TransformWorldToHClip(world);
                o.paint = paint;
                o.n = TransformObjectToWorldNormal(n);
                o.v = GetWorldSpaceNormalizeViewDir(world);
                o.finish = finish;
                o.local = p;
                return o;
            }

            half4 Frag(Surface i) : SV_Target
            {
                // The bastion and the two new FBXs share per-face paint,
                // metalness, baked occlusion and unbounded lamp intensity.
                half3 n = normalize(i.n), v = normalize(i.v);
                half3 metal = i.paint.rgb;
                if (i.finish.y > 2 && metal.b > metal.r)
                    metal = lerp(metal,half3(1,.21,.004),_Unlatched);
                half ao = 1-.9*i.finish.x;
                half3 light = normalize(half3(-.47,.78,-.53));
                half3 bounce = normalize(half3(.64,-.74,-.33));
                half3 rim = normalize(half3(.46,.75,.48));
                half3 halfWay = normalize(light+v);
                half3 glossNormal = n;
                #if defined(_POD)
                    // Carry the reflected light across the individual plates
                    // while keeping the facets and their recessed joints.
                    float3 radial = i.local-float3(.19,0,0);
                    if (abs(length(radial)-1.5)<.042)
                    {
                        half3 dome = TransformObjectToWorldNormal(normalize(radial));
                        glossNormal = normalize(lerp(n,dome,.88));
                        n = normalize(lerp(n,dome,.46));
                    }
                #endif
                half3 diffuse = half3(.065,.075,.16) + saturate(dot(n,light))*half3(1.08,1.07,1.13)
                    + saturate(dot(n,bounce))*half3(.21,.24,.47)
                    + saturate(dot(n,rim))*half3(.14,.76,1.5);
                half shine = saturate(dot(glossNormal,halfWay));
                half edge = pow(1-saturate(dot(glossNormal,v)),4);
                half3 reflection = (pow(shine,45)*.57+pow(shine,160)*1.3)*half3(.8,.9,1)
                                 + edge*half3(.15,.52,.95);
                half3 surface = (metal*diffuse+reflection*i.paint.a)*ao;
                #if defined(_POD)
                    half belt = exp2(-abs(i.local.y)*10)*saturate(2.4-length(radial));
                    surface += half3(.7,.056,.004)*belt;
                    surface += half3(.14,.65,1)*pow(saturate(dot(glossNormal,normalize(rim+v))),28);
                #endif
                surface += metal*i.finish.y*(1+.07*sin(_Time.y*5));
                return half4(surface,1);
            }
            ENDHLSL
        }
    }
}
