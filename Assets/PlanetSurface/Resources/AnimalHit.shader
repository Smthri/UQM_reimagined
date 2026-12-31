Shader "UQM/Planet Surface/Animal hit"
{
    Properties
    {
        [PerRendererData] _MainTex("Creature", 2D) = "white" {}
        [PerRendererData] _Tile("Frame size", Vector) = (.5,.5,0,0)
        [PerRendererData] _Hit("Direction, progress, stun", Vector) = (0,1,0,0)
        [PerRendererData] _Entry("Impact point", Vector) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" "DisableBatching"="True" }
        Pass
        {
            Blend One OneMinusSrcAlpha
            ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _Tile, _Hit, _Entry;
            CBUFFER_END

            struct Varyings
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                float2 frame : TEXCOORD1;
                float2 ray : TEXCOORD2;
            };

            Varyings Vert(float3 vertex : POSITION, float2 uv : TEXCOORD0)
            {
                Varyings o;
                // The flipbooks use centered, full-rect sprites. Leave room
                // outside the silhouette for the recoil and flying sparks.
                float2 corner = sign(vertex.xy) * .5;
                float2 center = uv - corner * _Tile.xy;
                vertex.xy *= 1.8;
                o.position = TransformObjectToHClip(vertex);
                float2 axis = _Hit.xy, side = float2(-axis.y, axis.x);
                o.ray = float2(dot(corner, axis), dot(corner, side)) * 1.8;

                // The bolt compresses the animal along its path. Survivors
                // spring back, while a final hit folds into the sample pod.
                float t = _Hit.z;
                float kick = 1.5 * sin(6.283185 * (.04 + .96*t)) * (1-t) * (1-t);
                float close = _Hit.w * smoothstep(.40, .97, t);
                float2 q = o.ray - float2(.11 * kick, 0);
                q /= float2(1 - .17*kick, 1 + .12*kick) * (1 - .76*close);
                o.frame = axis*q.x + side*q.y;
                o.uv = center + o.frame * _Tile.xy;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float t = _Hit.z;
                half4 body = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv);
                body.a *= step(max(abs(i.frame.x), abs(i.frame.y)), .4999);

                // Sweep UQM's white, gold and red damage colors over the
                // moving pose. Retain the original highlights and shadows.
                float phase = saturate(t - i.ray.x*.35);
                half3 heat = lerp(half3(1,.97,.70), half3(1,.42,.025), smoothstep(.02,.39,phase));
                heat = lerp(heat, half3(1,.032,.055), smoothstep(.34,.68,phase));
                half light = saturate(dot(body.rgb, half3(.6,1.2,.2)));
                half flash = 1 - smoothstep(.08,.93,phase);
                body.rgb = lerp(body.rgb, heat * (.42 + .78*light) + body.rgb*.5, flash);
                float capture = _Hit.w * smoothstep(.48,.87,t);
                body.rgb = lerp(body.rgb, half3(.68,1,.86), capture);

                // A bright cross at the entry point and nine unequally
                // spaced streaks on a coarse grid, aligned to the bolt.
                float2 p = round(i.ray * 64) / 64;
                float2 offset = abs(p - _Entry.xy * (1-capture));
                float gleam = max(1 - smoothstep(.02,.50,t), capture);
                float star = (offset.x+.036)*(offset.y+.024);
                float spark = 1 - smoothstep(.006,.008,star / max(.001,gleam));
                float sector = atan2(p.y,p.x+.0001) * (9 / 6.283185);
                float n = round(sector);
                float seed = frac((n+9) * (4.0/9));
                float r = length(p);
                float travel = t * (2-t);
                float along = r - (.23 + travel*(.34+.23*seed));
                float across = abs(sector - n + .14*sin(5*n)) * r;
                float streak = abs(along) * 7 + across * 14;
                float sparks = 1 - smoothstep(.7,1,streak + .66*t);
                float rim = abs(r - .16 - .51*travel);
                float wave = (1 - smoothstep(.007,.027,rim)) * saturate(abs(p.y)*4 - .45);
                float fade = 1 - smoothstep(.32,.94,t);
                half core = saturate(spark + (sparks + .58*wave)*fade);
                half glow = gleam * saturate(1-length(offset)*4) +
                    fade * (.6*saturate(1-streak*.45) + .25*saturate(1-rim*11));
                half3 edge = lerp(half3(1,.077,.06), half3(.035,1,.48), capture);
                half3 energy = edge*glow + lerp(half3(1,.73,.28), half3(1,1,.92), spark)*core;
                half opacity = saturate(core + .56*glow);
                return half4(energy, opacity) + half4(body.rgb*body.a, body.a)*(1-opacity);
            }
            ENDHLSL
        }
    }
}
