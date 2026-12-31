Shader "UQM/Solar System/Planet Halo"
{
    Properties
    {
        _Intensity("Marker strength", Range(0,1)) = 1
        _Trader("Melnorme marker", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent+10" "RenderType"="Transparent"
               "RenderPipeline"="UniversalPipeline" "DisableBatching"="True" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Intensity, _Trader;
            CBUFFER_END

            struct Varyings
            {
                float4 pos : SV_POSITION;
                float2 offset : TEXCOORD0;
                float radius : TEXCOORD1;
                float scale : TEXCOORD2;
            };

            Varyings Vert(float3 position : POSITION)
            {
                Varyings o;
                // The Blender card spans the globe. Expand the corners to fit a
                // fixed pixel glow even when the globe is only a few pixels wide.
                float3 center = TransformObjectToWorld(float3(0,0,0));
                float pixelSize = unity_OrthoParams.y / _ScaledScreenParams.y;
                float2 corner = (TransformObjectToWorld(position).xy - center.xy) / pixelSize;
                o.scale = clamp(_ScaledScreenParams.y / 900, 1, 2.5);
                float globeRadius = abs(corner.y);
                float gap = clamp(globeRadius * .12 + 2.8 * o.scale, 3.5 * o.scale, 14 * o.scale);
                // Keep the trader ring outside the ordinary hover and course markers.
                o.radius = _Trader > .5 ? globeRadius * 1.12 + 12 * o.scale : globeRadius + gap;
                o.offset = sign(corner) * (o.radius + 12 * o.scale);
                o.pos = TransformWorldToHClip(center + float3(o.offset * pixelSize, 0));
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float d = abs(length(i.offset) - i.radius);
                if (_Trader > .5)
                {
                    // Four bright diamonds interrupt the gold arcs. Both stay
                    // legible on the smallest worlds in the system overview.
                    float2 p = abs(i.offset);
                    float axis = min(p.x, p.y);
                    float diamond = abs(max(p.x, p.y) - i.radius) + axis;
                    float gem = saturate(4.3 * i.scale + .5 - diamond);
                    float arc = saturate(1.25 * i.scale + .5 - d) * smoothstep(5 * i.scale, 7 * i.scale, axis);
                    float core = max(arc, gem);
                    float haze = .55 * exp2(-d / (2.8 * i.scale));
                    half3 gold = lerp(half3(.92,.13,.005), half3(1,.62,.035), core);
                    gold = lerp(gold, half3(1,.95,.48), gem);
                    return half4(gold, _Intensity * lerp(haze, 1, core));
                }
                float width = (.43 + .66 * _Intensity) * i.scale;
                float edge = saturate(width + .5 - d);
                float glow = .32 * exp2(-d / (1.95 * i.scale));
                half3 cyan = lerp(half3(.005,.56,1), half3(.18,.96,1), edge);
                return half4(cyan, _Intensity * lerp(glow, 1, edge));
            }
            ENDHLSL
        }
    }
}
