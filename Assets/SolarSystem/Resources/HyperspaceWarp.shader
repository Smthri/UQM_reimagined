Shader "UQM/Solar System/Hyperspace Warp"
{
    Properties
    {
        [PerRendererData] _MainTex("Curtain", 2D) = "white" {}
        _Warp("Jump", Vector) = (.5, .5, 1, 0)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Cull Off ZWrite Off ZTest [unity_GUIZTestMode]
            Blend One One
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            // Screen position of the flagship, screen aspect, jump progress.
            float4 _Warp;
            float _ViewWidth;
            struct Varyings { float4 position:SV_POSITION; float2 uv:TEXCOORD0; };
            Varyings Vert(float3 p:POSITION, float2 uv:TEXCOORD0)
            {
                Varyings o;
                o.position = TransformObjectToHClip(p);
                o.uv = uv;
                return o;
            }

            // Each angular cell carries a star. A fixed width across the
            // ray keeps the tips sharp as the tails stretch outwards.
            float Streaks(float angle, float r, float speed, float count)
            {
                float cell = angle * count;
                float3 seed = frac((floor(cell) + 1) * float3(.1031, .1030, .0973));
                seed += dot(seed, seed.yzx + 33.33);
                seed = frac((seed.xxy + seed.yzz) * seed.zyx);
                float across = abs(frac(cell) - (.2 + .6 * seed.x)) * r * (TWO_PI / count);
                float behind = frac(seed.y + speed * (.6 + seed.z)) * 1.6 - r;
                float tail = saturate(1 - abs(behind) / (behind > 0 ? .012 + .14 * speed : .004));
                return saturate(1 - across * 635) * tail * (.15 + .85 * seed.z);
            }

            half4 Frag(Varyings i):SV_Target
            {
                clip(_ViewWidth - i.uv.x);
                float2 p = (i.uv - _Warp.xy) * float2(_Warp.z, 1);
                p = (floor(p * 640) + .5) / 640;
                float t = _Warp.w, r = length(p);
                float angle = atan2(p.y, p.x) / TWO_PI + .5;
                float charge = smoothstep(.02, .4, t);
                float jump = smoothstep(.54, .72, t);
                float3 tint = lerp(float3(.09, .54, 1), float3(1, .13, .04), jump);

                float speed = 1.8 * t * t;
                float rays = Streaks(angle, r, speed, 216)
                           + .45 * Streaks(angle, r, .64 * speed, 423);
                float3 light = rays * (tint + .22) * smoothstep(.084, .25, r);

                // Collapse the blue field onto the hull, then launch a red
                // shock front from the exact same point as the ship vanishes.
                float radius = lerp(.29, .098, smoothstep(0, .53, t)) * (1 - jump)
                             + 4 * max(0, t - .72);
                float d = abs(r - radius);
                float energy = .76 + .24 * sin(12 * TWO_PI * angle + 24 * t);
                light += energy * (tint * .6 * exp2(-d * 46) + (tint + .5) * exp2(-d * 370));
                float burst = exp2(-abs(t - .72) * 17);
                light += burst * (float3(1, .69, .48) * 2 * exp2(-r * 14)
                       + float3(1, .35, .15) * exp2(-abs(p.y) * 175 - abs(p.x) * 4));

                // Add only the light from the drive. Space remains visible throughout.
                return half4(light * charge * (1 - smoothstep(.82, 1, t)), 0);
            }
            ENDHLSL
        }
    }
}
