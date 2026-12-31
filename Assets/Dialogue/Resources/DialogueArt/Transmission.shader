Shader "UQM/Dialogue/Transmission"
{
    Properties
    {
        [PerRendererData] _MainTex("Palette atlas", 2D) = "white" {}
        [HideInInspector] _LitAtlas("Restored lighting", 2D) = "white" {}
        [HideInInspector] _LightBlend("Power restoration", Range(0, 1)) = 0
        [Toggle(_NATIVE_PIXELS)] _NativePixels("Native pixels (straight alpha)", Float) = 0
        _Scanline("Scanline strength", Range(0, 0.35)) = 0.15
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
            #pragma shader_feature_local_fragment _NATIVE_PIXELS
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            TEXTURE2D(_LitAtlas);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_TexelSize;
                float _Scanline;
                float _LightBlend;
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

            half4 Frag(Varyings i) : SV_Target
            {
                #if defined(_NATIVE_PIXELS)
                // Title lettering, font glyphs and pointers are already pixel art.
                half4 texel = SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_PointClamp, i.uv, 0);
                half3 rgb = texel.rgb;
                #else
                // The Blender cels have four texels per original pixel on
                // each axis. Sample the centre of each 2x2 block to combine
                // four lighting samples into one sharp 486x214 pixel grid.
                float2 cell = floor(i.uv * _MainTex_TexelSize.zw * .5);
                float2 uv = (cell * 2 + 1) * _MainTex_TexelSize.xy;
                // The docked flagship shares this pixel grid and scanline
                // pass. Undo premultiplication at its antialiased edges.
                half4 texel = SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_LinearClamp, uv, 0);
                half3 rgb = texel.rgb / max(texel.a, .001h);
                if (_LightBlend > 0)
                    rgb = lerp(rgb, SAMPLE_TEXTURE2D_LOD(_LitAtlas, sampler_LinearClamp, uv, 0).rgb, _LightBlend);
                #endif

                // Integer screen-space pitch keeps lines level across moving
                // tiles and avoids moiré when the canvas scales.
                float pitch = max(3.0, round(_ScreenParams.y / 270.0));
                float d = abs(frac((i.position.y - .5) / pitch + .5) - .5);
                half stripe = 1.0 - smoothstep(0.0, .35, d);
                return half4(rgb * (1 - _Scanline * stripe), texel.a) * i.color;
            }
            ENDHLSL
        }
    }
}
