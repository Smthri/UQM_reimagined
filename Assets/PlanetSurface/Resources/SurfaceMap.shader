Shader "UQM/Planet Surface/Relief"
{
    Properties
    {
        [HideInInspector] _ZTest("Depth test", Int) = 4
        [HideInInspector] _ZWrite("Depth write", Int) = 1
        [HideInInspector] _Cell("Surface type", Float) = 0
        [HideInInspector] _Seed("Seed", Float) = 0
        [HideInInspector] _Scale("Span", Float) = 1
        [HideInInspector] _Expand("Magnification", Float) = 0
        [HideInInspector] _Opacity("Surface detail", Float) = 1
        [HideInInspector] _Shield("Shield", Float) = 0
        [HideInInspector] _Scan("Sweep", Float) = -1
        [HideInInspector] _Beam("Scan tint", Color) = (1,1,1,1)
        [NoScaleOffset] _MainTex("Planet atlas", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-100" }
        Pass
        {
            Cull Off
            ZTest [_ZTest]
            ZWrite [_ZWrite]
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_TexelSize;
                float _Cell, _Seed, _Expand, _Scale, _Scan, _Shield, _Opacity;
                float4 _Beam;
            CBUFFER_END
            struct Varyings { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; half alpha : COLOR; };
            Varyings Vert(float3 p : POSITION, float2 uv : TEXCOORD0, half4 tint : COLOR)
            {
                Varyings o;
                o.pos = TransformObjectToHClip(p);
                o.uv = (uv-.5)*_Scale+.5;
                o.alpha = _Expand > 0 ? _Opacity : tint.a;
                return o;
            }

            float hash(float2 p)
            {
                float3 a = frac(float3(p.xyx + _Seed) * float3(.1031,.1030,.0973));
                a += dot(a,a.yzx+33.33);
                return frac((a.x+a.y)*a.z);
            }

            float rock(float2 p)
            {
                float2 k = floor(p), f = frac(p);
                f = f*f*(3-2*f);
                return lerp(lerp(hash(k),hash(k+float2(1,0)),f.x),
                            lerp(hash(k+float2(0,1)),hash(k+1),f.x),f.y);
            }

            // Terraced outcrops with a sun-facing lip and an impact basin in
            // some cells. Evaluate in fixed map pixels, independent of the lens.
            float heightAt(float2 p)
            {
                float2 q = p/104;
                float2 cell = floor(q);
                float2 offset = float2(hash(cell),hash(-cell+8));
                float d = length(frac(q)-.3-.4*offset);
                float r = .09 + .17*offset.y;
                float crater = smoothstep(r-.07,r,d) - .7*smoothstep(r,r+.1,d) - .3;
                float h = .5*rock(p/34) + .27*rock(p/13) + .12*rock(p/5);
                return floor(10*(h + step(.56,offset.x)*crater*.56));
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 uv = i.uv;
                float2 edge = .5-abs(uv-.5);
                clip(min(edge.x, edge.y)+_Expand);
                float2 tile = float2(fmod(_Cell,8),floor(_Cell/8));
                float2 st = float2(frac(uv.x + frac(_Seed/256.)), uv.y);
                float2 inset = 4 * _MainTex_TexelSize.xy;
                float2 tc = (tile + clamp(st, inset, 1 - inset)) / 8;
                half3 rgb = SAMPLE_TEXTURE2D_LOD(_MainTex,sampler_MainTex,tc,0).rgb;
                if (_Cell < 50 && _Expand > 0)
                {
                    // The orbital chart shows the painted geography. Bring in
                    // local cliffs and crater lips as the lander approaches.
                    float2 p = floor(float2(frac(uv.x),uv.y)*float2(1936,600));
                    float h = heightAt(p);
                    float lip = h-heightAt(p+float2(-2,2));
                    half3 broad = SAMPLE_TEXTURE2D_LOD(_MainTex,sampler_MainTex,tc,2).rgb;
                    half3 ground = lerp(rgb, broad, .50);
                    ground = (.015 + ground*.72)*(.53 + h*.108 + .14*hash(p));
                    ground *= clamp(1 + .39*lip,.38,1.65);
                    ground += half3(.016,.025,.034)*max(0,lip);
                    rgb = lerp(rgb, ground, _Expand);
                }
                float2 grid = abs(frac(uv*float2(12,4)+.5)-.5);
                float lines = 1-step(.006,min(grid.x,grid.y*1.4));
                rgb += half3(.05,.12,.15)*lines*(1-saturate(_Expand*3));
                // Show the polar boundary only at ground level.
                float limit = smoothstep(.86,1.,_Opacity);
                if (edge.y < 0) rgb = lerp(rgb,rgb*.18 + half3(.002,.005,.014),limit);
                if (edge.y >= 0 && edge.y < .003) rgb += half3(.13,.22,.29)*limit;
                if (_Shield > 0) rgb = rgb*.42 + half3(.22,.004,.012);
                float d = _Scan-(1-uv.y);
                if (d >= 0)
                {
                    // Ease each channel in and out without dimming the chart
                    // or the contacts that the sweep has already uncovered.
                    float gain = smoothstep(0, .08, _Scan) * (1 - smoothstep(.88, 1, _Scan));
                    rgb = lerp(rgb, _Beam.rgb * (.09+dot(rgb,half3(.4,.8,.25))),.55*gain);
                    rgb += _Beam.rgb*gain*(.55*exp(-d*31)+1.3*step(d,.008));
                }
                return half4(rgb,i.alpha);
            }
            ENDHLSL
        }
    }
}
