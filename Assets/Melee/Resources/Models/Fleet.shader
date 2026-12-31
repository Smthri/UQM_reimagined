Shader "UQM/Melee/Fleet"
{
    Properties
    {
        [NoScaleOffset] _BaseMap("Hull paints", 2D) = "white" {}
        _Exposure("Hull brightness", Range(0,3)) = 1.1
        _LampPower("Lamp brightness", Range(0,3)) = 1.5
        [HideInInspector] _FuelGauge("Fuel rows, capacity", Vector) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_TexelSize;
                float4 _FuelGauge;
                half _Exposure;
                half _LampPower;
            CBUFFER_END

            struct Mesh
            {
                float3 position : POSITION;
                float3 normal : NORMAL;
                float2 uv : TEXCOORD0;
                float2 paint : TEXCOORD1; // tile ID and ambient occlusion
                float2 finish : TEXCOORD2; // metallic, roughness or negative emission
            };

            struct Varyings
            {
                float4 position : SV_POSITION;
                float4 atlas : TEXCOORD0;
                half2 finish : TEXCOORD1;
                half3 normal : TEXCOORD2;
                half lift : TEXCOORD3;
                float3 local : TEXCOORD4;
            };

            Varyings Vert(Mesh input)
            {
                Varyings output;
                output.position = TransformObjectToHClip(input.position);
                output.normal = TransformObjectToWorldNormal(input.normal);
                output.atlas = float4(input.uv, input.paint);
                output.finish = input.finish;
                output.local = input.position;
                // Looking down +Z, negative depth is the raised side. Measure
                // the deck's tilt independently of hull thickness and yaw.
                float2 slope = -GetObjectToWorldMatrix()[2].xy;
                float bank = saturate(length(slope) / 0.39);
                output.lift = clamp(dot(slope, input.position.xy) / 2.5, -bank, bank);
                return output;
            }

            // Red through amber as in the original FUEL_COLOR_TABLE.
            // Partially filled rows glow in proportion to their fuel.
            half4 FuelLight(float row, float amount)
            {
                half3 unlit = half3(.046, .008, .012);
                half3 lit = half3(.65 + .06 * row, .014 + .006 * row * row, .006);
                return half4(lerp(unlit, lit * _LampPower, saturate(amount)), 1);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                // Each 64x64 tile repeats independently. Estimate its footprint
                // before wrapping so panel seams do not contaminate mip choice.
                float2 texel = input.atlas.xy * 64;
                float2 dx = ddx(texel), dy = ddy(texel);
                float lod = clamp(0.5 * log2(max(1, max(dot(dx,dx), dot(dy,dy)))) - 0.6, 0, 6);
                float index = round(input.atlas.z);
                float2 tile = float2(fmod(index, 16), floor(index / 16));
                float2 uv = (tile + frac(input.atlas.xy)) * (64 * _BaseMap_TexelSize.xy);
                half3 color = SAMPLE_TEXTURE2D_LOD(_BaseMap, sampler_BaseMap, uv, lod).rgb;
                half metal = input.finish.x, rough = input.finish.y;
                if (_FuelGauge.y > 0)
                {
                    // Invert the Starter FBX scale and deck axis. End lamps
                    // follow the row spacing in the two tank geometry.py files.
                    float3 p = input.local * float3(10, 10, -10);
                    bool twin = _FuelGauge.y == 10;
                    if (rough < 0 && abs(p.x) > .8)
                    {
                        float row = floor(p.z / (twin ? .064 : .057) + .5 * _FuelGauge.y);
                        return FuelLight(row, _FuelGauge.x - row);
                    }

                    // Repeat the level across the roof so it stays readable
                    // from above. Leave the filler cap and clamps exposed.
                    float span = twin ? .53 : .69;
                    float rail = abs(abs(p.y) - (twin ? .094 : .128));
                    if (abs(p.x) < span && rail < .034 &&
                        (twin ? p.z > .575 : (p.z > 0 && p.z < .5)))
                    {
                        float mark = (.5 - .5 * p.x / span) * _FuelGauge.y;
                        if (frac(mark) > .91) return half4(.009, .013, .021, 1);
                        // Glow along the active cell even if its filled tip
                        // is smaller than a pixel in the fleet thumbnail.
                        float glow = .35 * saturate(_FuelGauge.x - floor(mark));
                        return FuelLight(floor(mark), max(glow, step(mark, _FuelGauge.x)));
                    }
                }
                if (rough < 0)
                    return half4(color * (0.25 - _LampPower * rough), 1);

                // Keep the Blender studio's light directions fixed in space
                // while the ships turn under the orthographic battle camera.
                half3 n = normalize(input.normal);
                half3 key = normalize(half3(5, 3, -9));
                half diffuse = saturate(dot(n, key));
                half3 reflected = normalize(key + half3(0, 0, -1));
                half highlight = pow(saturate(dot(n, reflected)), lerp(80, 8, rough));
                half3 lighting = half3(0.18, 0.20, 0.28) + diffuse * half3(1.1, 1.05, 1);
                lighting += saturate(dot(n, normalize(half3(-6,-4,-4)))) * half3(0.29, 0.46, 0.70);
                half3 rim = saturate(dot(n, normalize(half3(-3,6,2)))) * half3(0.11, 0.28, 0.54);
                half3 hull = lighting * color * (1 - 0.38 * metal);
                hull += highlight * lerp(half3(0.08,0.08,0.08), color, metal);
                // Distinguish the high and low wings even at distant combat zoom.
                half high = saturate(input.lift);
                half low = saturate(-input.lift);
                half3 lit = (hull + rim) * (1 - 0.72 * low);
                lit += high * (0.28 * color + half3(0.11, 0.24, 0.43));
                return half4(lit * input.atlas.w * _Exposure, 1);
            }
            ENDHLSL
        }
    }
}
