// Full-screen outline for the toon and pixelated looks: draws a palette
// coloured line wherever scene depth or normals jump. Runs through URP's
// Full Screen Pass renderer feature, before transparents.
Shader "Hidden/Aphae/EdgeOutline"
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
            Name "EdgeOutline"

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareNormalsTexture.hlsl"

            // Set globally by the style manager (linear colour; thickness in texels).
            float4 _AphaeOutlineColor;
            float _AphaeOutlineThickness;
            float _AphaeOutlineDepth;
            float _AphaeOutlineNormal;

            float EyeDepth(float2 uv)
            {
                return LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;
                half4 color = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_PointClamp, uv);

                // Texel size of the render target, correct at reduced render scale.
                float2 texel = _ScreenSize.zw * max(_AphaeOutlineThickness, 0.5) * 0.5;
                float2 uvA = uv + float2(-texel.x, -texel.y);
                float2 uvB = uv + float2(texel.x, texel.y);
                float2 uvC = uv + float2(-texel.x, texel.y);
                float2 uvD = uv + float2(texel.x, -texel.y);

                // Roberts cross on linear depth. The threshold grows with
                // distance and at grazing angles, so the floor does not band.
                float depthCentre = EyeDepth(uv);
                float depthEdge = abs(EyeDepth(uvA) - EyeDepth(uvB)) + abs(EyeDepth(uvC) - EyeDepth(uvD));
                float3 normalCentre = SampleSceneNormals(uv);
                float3 viewDir = normalize(mul((float3x3)UNITY_MATRIX_I_V, float3(0.0, 0.0, 1.0)));
                float facing = saturate(abs(dot(normalCentre, viewDir)));
                float depthLimit = _AphaeOutlineDepth * depthCentre * lerp(4.0, 1.0, facing);
                float edge = step(depthLimit, depthEdge);

                // Roberts cross on normals for creases depth cannot see.
                float3 normalA = SampleSceneNormals(uvA) - SampleSceneNormals(uvB);
                float3 normalB = SampleSceneNormals(uvC) - SampleSceneNormals(uvD);
                float normalEdge = sqrt(dot(normalA, normalA) + dot(normalB, normalB));
                edge = max(edge, step(_AphaeOutlineNormal, normalEdge));

                color.rgb = lerp(color.rgb, _AphaeOutlineColor.rgb, edge * _AphaeOutlineColor.a);
                return color;
            }
            ENDHLSL
        }
    }

    Fallback Off
}
