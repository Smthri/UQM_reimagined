Shader "UQM/Planet Surface/Lander Shield"
{
    Properties
    {
        _FieldColor("Field", Color) = (.05,.78,1,1)
        _RimColor("Rim", Color) = (.84,1,1,1)
        [PerRendererData] _Progress("Pulse", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+10" "RenderType"="Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _FieldColor, _RimColor;
                float _Progress;
            CBUFFER_END

            struct Varyings { float4 position : SV_POSITION; float2 hullXY : TEXCOORD0; };

            Varyings Vert(float3 position : POSITION)
            {
                Varyings o;
                o.position = TransformObjectToHClip(position);
                o.hullXY = position.xy * 2;
                return o;
            }

            // Mirror the outline of the original shield. A tapered bow meets
            // two straight outriggers and a flat stern, rounded by the field.
            float HullDistance(float2 p)
            {
                p.x = abs(p.x);
                if (p.y > 0)
                {
                    float2 side = float2(.36, -.50);
                    p.y -= .50;
                    float2 nearest = side * saturate(dot(p, side) / dot(side, side));
                    return length(p - nearest) * sign(dot(p, float2(-side.y, side.x)));
                }
                float2 q = float2(p.x, -p.y) - .36;
                return length(max(q, 0)) + min(max(q.x, q.y), 0);
            }

            // Two staggered grids of hexagonal cells along the shield edge.
            float Lattice(float2 p)
            {
                float2 stepSize = float2(1, 1.73205);
                float2 a = (frac(p / stepSize) - .5) * stepSize;
                float2 b = (frac(p / stepSize + .5) - .5) * stepSize;
                float2 cell = abs(dot(a,a) < dot(b,b) ? a : b);
                return smoothstep(.42, .49, max(cell.x, dot(cell, float2(.5, .866025))));
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float t = _Progress;
                float wave = t * (2 - t);
                float d = HullDistance(i.hullXY) - (.21 + .08 * wave);
                float rim = 1 - smoothstep(.009, .024, abs(d));
                float glow = 1 - smoothstep(0, .115, abs(d));
                float echo = 1 - smoothstep(.003, .015, abs(d - .035 - .12 * wave));
                float cells = Lattice(i.hullXY * 7) * smoothstep(-.27, -.03, d) * (1 - step(0, d));
                float shine = rim + echo * .55 + cells * .35;
                half3 rgb = lerp(_FieldColor.rgb * half3(.18,.36,.94), _FieldColor.rgb, glow);
                rgb = lerp(rgb, _RimColor.rgb, saturate(shine));
                float alpha = saturate(.70 * glow + .44 * cells + rim + .68 * echo);
                return half4(rgb, alpha * (1 - smoothstep(.35, 1, t)));
            }
            ENDHLSL
        }
    }
}
