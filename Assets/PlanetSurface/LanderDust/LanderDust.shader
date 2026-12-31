Shader "UQM/Planet Surface/Lander Dust"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Varyings
            {
                float4 position : SV_POSITION;
                float4 shape : TEXCOORD0;
                half4 color : COLOR;
            };

            Varyings Vert(float3 vertex : POSITION, float4 shape : TEXCOORD0, half4 color : COLOR)
            {
                Varyings o;
                o.position = TransformObjectToHClip(vertex);
                o.shape = shape;
                o.color = color;
                return o;
            }

            float Hash(float2 p)
            {
                float3 q = frac(p.xyx * float3(.1031, .103, .0973));
                q += dot(q, q.yzx + 33.33);
                return frac((q.x + q.y) * q.z);
            }

            float Noise(float2 p)
            {
                float2 k = floor(p), f = smoothstep(0, 1, frac(p));
                return lerp(lerp(Hash(k), Hash(k + float2(1,0)), f.x),
                            lerp(Hash(k + float2(0,1)), Hash(k + 1), f.x), f.y);
            }

            half4 Billow(float2 p, float seed, float age, half4 color)
            {
                // Erode the rim as the plume rolls out. The noise moves with
                // each puff and its age so it freezes with the simulation.
                float2 q = p * 2.65 + seed * 53 + float2(.8, -1.35) * age;
                float folds = Noise(q);
                float grit = Noise(2.7 * q + age);
                float rim = .48 + .33 * folds + .17 * grit - .14 * age;
                float density = saturate(2.7 * (rim - length(p)) + (grit - .5) * age);
                float light = saturate(.52 + dot(p,float2(-.35,.62)) + .72 * (folds - .5) + .2 * (grit - .5));
                // The ground is lit from the upper left. Let a short shadow
                // show through on the far side, especially on bright terrain.
                float shade = saturate(3.8 * (rim - length(p - float2(.13,-.2))));
                density = floor(density * 5 + .5) / 5;
                color.rgb *= lerp(.065, .19 + .34 * floor(light * 5), saturate(density * 1.8));
                color.a *= density + .46 * shade * (1 - density);
                return color;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 p = i.shape.xy;
                float kind = i.shape.z, age = i.shape.w;
                // Align the dust to a coarse screen-space grid.
                float pitch = max(1, round(min(_ScreenParams.x / 720, _ScreenParams.y / 405)));
                float2 snap = (.5 - frac(i.position.xy / pitch)) * pitch;
                p += ddx(p) * snap.x + ddy(p) * snap.y;
                half4 color = i.color;
                if (kind < 0) return Billow(p, -kind, age, color);

                // Grain IDs follow DustProfiles.Grain. Use facets, a hot core
                // or a broken spray ring to keep small particles recognizable.
                const int crystal = 2, ember = 3, spray = 4, spore = 5, prism = 6;
                int grain = (int)round(kind);
                float2 a = abs(p);
                float r = length(p);
                if (grain == crystal || grain == prism)
                {
                    r = a.x + a.y;
                    color.rgb *= p.x < 0 ? 1.65 : .63;
                    if (r < .4) color.rgb += .65;
                }
                else if (grain == ember)
                {
                    color.rgb *= r < .52 ? 1.65 : .58;
                }
                else if (grain == spray || grain == spore)
                {
                    if (grain == spray && age > .72) r = abs(r - .68) * 4.4;
                    else color.rgb *= length(p + float2(.23,-.28)) < .34 ? 1.65 : .78;
                }
                else
                {
                    r = max(max(a.x, a.y), .67 * (a.x + a.y));
                    color.rgb *= p.y > .12 ? 1.24 : .55;
                }
                if (r > .72 && grain != ember && grain != spray) color.rgb *= .26;
                color.a *= 1 - step(1, r);
                return color;
            }
            ENDHLSL
        }
    }
}
