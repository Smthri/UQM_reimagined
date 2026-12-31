Shader "UQM/Hyperspace/Chart Sky"
{
    Properties
    {
        [PerRendererData] _MainTex ("Texture", 2D) = "white" {}
        [Toggle] _Quasi ("QuasiSpace", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Cull Off ZWrite Off ZTest [unity_GUIZTestMode]
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Quasi;
            CBUFFER_END

            struct Vertex { float4 position : SV_POSITION; float2 uv : TEXCOORD0; };
            Vertex Vert(float3 position : POSITION, float2 uv : TEXCOORD0)
            {
                Vertex o;
                o.position = TransformObjectToHClip(position);
                o.uv = uv;
                return o;
            }

            float3 Hash(float2 p)
            {
                float3 h = frac(p.xyx * float3(.1031, .1030, .0973));
                h += dot(h, h.yzx + 33.33);
                return frac((h.xxy + h.yzz) * h.zyx);
            }

            float Noise(float2 p)
            {
                float2 k = floor(p), f = frac(p);
                f = f * f * (3 - 2 * f);
                return lerp(lerp(Hash(k).x, Hash(k + float2(1,0)).x, f.x),
                            lerp(Hash(k + float2(0,1)).x, Hash(k + 1).x, f.x), f.y);
            }

            float Dust(float2 p, float pitch, float size)
            {
                float3 seed = Hash(floor(p / pitch));
                float2 delta = (frac(p / pitch) - .1 - .8 * seed.xy) * pitch;
                return (.1 + .9 * seed.z * seed.z) * exp2(-dot(delta, delta) / (size * size));
            }

            half4 Frag(Vertex v) : SV_Target
            {
                // Faint, stationary pinpricks stay smaller and dimmer than
                // the selectable stars even at maximum magnification.
                float2 p = (v.uv - .5) * 676;
                float2 q = float2(p.x, p.y * 1.4 - p.x * .8) / 156;
                q += float2(Noise(q * .77), Noise(q + 3)) * 1.45;
                float fog = .52 * Noise(q) + .26 * Noise(q * 2.1)
                          + .14 * Noise(q * 4.3) + .08 * Noise(q * 9.4);
                float filament = 1 - abs(fog * 2 - 1);
                float3 sky = float3(.009, .0015, .008) + float3(.11, .004, .009) * fog * fog;
                sky += float3(.055, .002, .002) * pow(saturate(filament), 9);
                sky += float3(.23, .095, .079) * Dust(p, 14, .66);
                sky += float3(.36, .24, .21) * Dust(p + 17, 29, .84);
                if (_Quasi > .5)
                    sky = sky.grb + float3(.001, .01, .005) + sky.r * float3(.02, .08, .34);
                return half4(sky * (1 - .46 * dot(v.uv - .5, v.uv - .5)), 1);
            }
            ENDHLSL
        }
    }
}
