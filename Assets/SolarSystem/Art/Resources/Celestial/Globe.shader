Shader "UQM/Solar System/Globe"
{
    Properties
    {
        [NoScaleOffset] _BaseMap("Surface atlas", 2D) = "white" {}
        [PerRendererData] _Cell("Surface type", Float) = 0
        [PerRendererData] _Spin("Rate and phase", Vector) = (0,0,0,0)
        [PerRendererData] _SunDirection("Fixed sun direction", Vector) = (0,0,0,0)
        [PerRendererData] _Shield("Shielded", Float) = 0
        [PerRendererData] _Tint("Light color", Vector) = (1,1,1,0)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "DisableBatching"="True" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull Off
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_TexelSize;
                float _Cell, _Shield;
                float4 _Spin, _Tint, _SunDirection;
            CBUFFER_END

            struct Varyings
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                half3 normal : TEXCOORD1;
                half3 sun : TEXCOORD2;
                half3 pointOS : TEXCOORD3;
            };

            Varyings Vert(float3 position : POSITION, float3 normal : NORMAL, float2 uv : TEXCOORD0)
            {
                Varyings o;
                o.pos = TransformObjectToHClip(position);
                o.normal = TransformObjectToWorldNormal(normal);
                o.pointOS = position;
                o.uv = uv + float2(_Spin.x * _Time.y + _Spin.y, 0);
                // UQM's illuminated sides point inwards. Tip the reference light
                // toward the camera to keep the day side legible on distant worlds.
                float2 toSun = -TransformObjectToWorld(float3(0,0,0)).xy;
                // Combat recenters the world around the fighters every frame.
                // A fixed light keeps the terminator from following the camera.
                o.sun = normalize(any(_SunDirection.xyz) ? _SunDirection.xyz :
                    float3(toSun, -.65 * max(length(toSun), .01)));
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                // Find the mip before wrapping U, so the scrolling seam stays crisp.
                float2 size = _BaseMap_TexelSize.zw / 8;
                float2 texel = i.uv * size;
                float2 dx = ddx(texel), dy = ddy(texel);
                // Stop while each tile still has its own row in the mip chain.
                float lod = clamp(.5 * log2(max(1, max(dot(dx, dx), dot(dy, dy)))) - .35, 0, log2(size.y));
                float2 tile = float2(fmod(_Cell, 8), floor(_Cell / 8));
                float2 uv = (tile + clamp(float2(frac(i.uv.x), i.uv.y), .5 / size, 1 - .5 / size)) / 8;
                half3 rgb = SAMPLE_TEXTURE2D_LOD(_BaseMap, sampler_BaseMap, uv, lod).rgb;
                half3 n = normalize(i.normal);
                half view = saturate(-n.z);
                if (_Cell == 60)
                {
                    half energy = saturate(.17 + view*.56 + rgb.r*.88);
                    half3 surface = _Tint.rgb * (.72 + energy*.7);
                    return half4(surface + smoothstep(.56,1.2,energy)*.79, 1);
                }
                if (_Cell == 61)
                {
                    // Shadow of the globe on Saturn's rings.
                    half3 p = TransformObjectToWorldDir(i.pointOS, false);
                    p = normalize(p) * length(i.pointOS);
                    half projection = max(0, dot(-p, i.sun));
                    half shade = smoothstep(.48, .51, length(p + projection*i.sun));
                    return half4(rgb * (.25 + .95*shade), 1);
                }

                half diffuse = dot(n, i.sun);
                half day = smoothstep(-.16, .23, diffuse);
                half limb = pow(1 - view, 2.7);
                half3 light = half3(.095,.106,.16) + (day*.28 + saturate(diffuse)*1.05);
                half3 color = rgb * light;
                color += (rgb*.54 + half3(.08,.18,.36)) * limb * (.49 + day);
                if (_Shield > 0)
                {
                    half pulse = .5 + .5 * sin(_Time.y*2.66 + view*20);
                    // Strength above one filters the surface through the
                    // shield on the close approach to Earth Starbase.
                    half3 filtered = half3(dot(color, half3(1,.65,.45)), color.gb * .05);
                    color = lerp(color,filtered,saturate(_Shield - 1));
                    color = color*.78 + _Tint.rgb * (.12 + .09*pulse + .82*limb);
                }
                return half4(color,1);
            }
            ENDHLSL
        }
    }
}
