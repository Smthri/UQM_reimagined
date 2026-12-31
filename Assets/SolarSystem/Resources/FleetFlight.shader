Shader "UQM/Solar System/Fleet Flight"
{
    Properties
    {
        [PerRendererData] _MainTex("Fitted fleet", 2D) = "black" {}
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Cull Off ZWrite Off ZTest [unity_GUIZTestMode]
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _Drives[13];
            CBUFFER_END

            struct Varyings
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            Varyings Vert(float3 position : POSITION, float2 uv : TEXCOORD0, half4 color : COLOR)
            {
                Varyings o;
                o.position = TransformObjectToHClip(position);
                o.uv = uv;
                o.color = color;
                return o;
            }

            // One randomly placed speck per cell. Soft edges retain the
            // faintest stars between screen pixels as the panel scales.
            float Stars(float2 p, float pitch, float size)
            {
                float2 cell = p / pitch;
                float3 h = frac(floor(cell).xyx * float3(.1031, .1030, .0973));
                h += dot(h, h.yzx + 33.33);
                h = frac((h.xxy + h.yzz) * h.zyx);
                float2 d = (frac(cell) - (.1 + .8 * h.xy)) * pitch;
                float r = dot(d, d) / (size * size);
                return (.2 + .8 * h.z * h.z) * (exp2(-r) + .05 * exp2(-.18 * r));
            }

            float Plume(float2 p, float radius, float depth, float phase)
            {
                float t = max(-p.y, 0) / depth;
                float pulse = .92 + .08 * sin(phase - 8 * t);
                float fuel = saturate(1 - t / pulse);
                float x = p.x / (radius * (.4 + .6 * fuel));
                float core = exp2(-x * x);
                float halo = .24 * exp2(-.18 * x * x);
                return (core + halo) * fuel * fuel * pulse * saturate(1.5 - p.y);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float time = _Time.y;
                const float2 size = float2(258, 192);
                float2 p = (i.uv - .5) * size;
                float light = .07 * Stars(p + float2(0, time * 2.2), 24, .68)
                            + .3 * Stars(p + float2(17, time * 6.4), 46, .86);
                float3 space = float3(.00091, .00212, .00651) + light * float3(.86, .92, 1);

                // The centre column is the flagship. Each escort has a little
                // room inside its own cell to drift out of phase with it.
                int slot = abs(p.x) < 70 ? 0 : 1 + 2 * min(5, (int)(i.uv.y * 6)) + (p.x > 0 ? 1 : 0);
                float phase = slot * 2.4;
                p -= float2(1.1 * sin(time * .63 + phase),
                            (slot == 0 ? 1.4 : .6) * sin(time * .89 + phase));
                float4 drive = _Drives[slot];
                float2 nozzle = p - drive.xy;
                float2 pair = float2(abs(nozzle.x) - drive.z, nozzle.y);
                if (slot == 0)
                {
                    float heat = Plume(nozzle, 2, drive.w, time * 7)
                               + .75 * Plume(pair - float2(0, 1.3), 1.5, drive.w * .74, time * 8 + 1);
                    space += heat * float3(1.1, .16, .02) + heat * heat * float3(.45, .43, .19);
                }
                else if (drive.w > 0)
                    space += Plume(pair, .85, drive.w, time * 7 + phase) * float3(.18, .58, .95);

                // Filtering against a transparent black clear gives premultiplied edges.
                half4 hull = SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_LinearClamp, p / size + .5, 0);
                return half4(hull.rgb + space * (1 - hull.a), 1) * i.color;
            }
            ENDHLSL
        }
    }
}
