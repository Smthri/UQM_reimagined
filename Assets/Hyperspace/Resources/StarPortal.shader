Shader "UQM/Hyperspace/Star Portal"
{
    Properties
    {
        _Tint ("Star color", Color) = (1, .9, .34, 1)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            Cull Off ZWrite Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            float4 _Tint;
            struct Vertex { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            Vertex Vert(float3 p : POSITION, float2 uv : TEXCOORD0)
            {
                Vertex v;
                v.pos = TransformObjectToHClip(p);
                v.uv = uv * 2 - 1;
                return v;
            }

            float Stars(float2 p)
            {
                float3 h = frac(floor(p).xyx * float3(.1031, .1030, .0973));
                h += dot(h, h.yzx + 33.33);
                float3 star = frac((h.xxy + h.yzz) * h.zyx);
                float2 d = abs(frac(p) - .14 - .72 * star.xy);
                return star.z * star.z * exp2(-22 * max(d.x, d.y));
            }

            half4 Frag(Vertex v) : SV_Target
            {
                float2 p = (floor(v.uv * 72) + .5) / 72;
                float r = length(p);
                float a = atan2(p.y, p.x);
                float t = _Time.y;

                // A pocket of TrueSpace keeps the shrinking ship legible.
                float3 sky = float3(.001, .003, .014);
                sky += float3(.012, .017, .065) * (.5 + .5 * sin(3 * a + 13 * r - t)) * r;
                sky += float3(.65, .86, 1.4) * Stars(p * 10);

                // The bright strands wind around the opening at the same
                // radius as the green rim of the QuasiSpace gate.
                float curl = 4 * a + 21 * r - 3 * t + .55 * sin(7 * a - 2 * t);
                float wave = .5 + .5 * cos(curl);
                float edge = r - .61 - .025 * sin(5 * a + 2 * t) - .014 * sin(11 * a - 4 * t);
                float thread = abs(edge - .082 * sin(curl));
                float sparks = .5 + .5 * sin(31 * a + 35 * r + 4 * t + 2 * sin(curl));
                float3 tint = _Tint.rgb;
                float3 plasma = tint * (.12 + .66 * wave * wave) * exp2(-abs(edge) * 15);
                plasma += tint * (.18 + .7 * sparks) * exp2(-thread * 58);
                plasma += (tint + .24) * exp2(-abs(edge) * 92);
                plasma += tint * wave * wave * (.07 + .44 * sparks) * exp2(-abs(edge - .12) * 13);
                // Compress the brightest overlaps together to preserve the star's hue.
                float peak = max(plasma.r, max(plasma.g, plasma.b));
                plasma /= 1 + .82 * max(0, peak - .72);
                return half4(sky + plasma, 1 - smoothstep(.68, .98, r));
            }
            ENDHLSL
        }
    }
}
