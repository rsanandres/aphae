// Optional finish for the pixelated look: snaps every pixel to the nearest
// of the game's palette colours, with a 4x4 ordered dither between them.
Shader "Hidden/Aphae/PaletteQuantize"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off
        ZTest Always
        Cull Off
        Blend Off

        Pass
        {
            Name "PaletteQuantize"

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            // Set globally by the style manager. Palette entries are sRGB values.
            #define APHAE_PALETTE_MAX 32
            float4 _AphaePalette[APHAE_PALETTE_MAX];
            float _AphaePaletteCount;
            float _AphaeDither;

            static const float Bayer4[16] =
            {
                 0.0,  8.0,  2.0, 10.0,
                12.0,  4.0, 14.0,  6.0,
                 3.0, 11.0,  1.0,  9.0,
                15.0,  7.0, 13.0,  5.0
            };

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;
                half4 color = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_PointClamp, uv);
                float3 srgb = LinearToSRGB(saturate(color.rgb));

                uint2 cell = uint2(uv * _ScreenSize.xy) % 4;
                float threshold = (Bayer4[cell.y * 4 + cell.x] + 0.5) / 16.0 - 0.5;
                float3 probe = srgb + threshold * _AphaeDither;

                float best = 1e9;
                float3 chosen = srgb;
                int count = (int)_AphaePaletteCount;
                for (int i = 0; i < APHAE_PALETTE_MAX; i++)
                {
                    if (i >= count)
                        break;
                    float3 delta = probe - _AphaePalette[i].rgb;
                    float distance = dot(delta, delta);
                    if (distance < best)
                    {
                        best = distance;
                        chosen = _AphaePalette[i].rgb;
                    }
                }

                return half4(SRGBToLinear(chosen), color.a);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
