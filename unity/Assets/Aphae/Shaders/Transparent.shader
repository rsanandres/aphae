// See-through flat colour: window glass, drag ghosts, blob shadows.
// Drawn after the outline pass, so it is never outlined.
Shader "Aphae/Transparent"
{
    Properties
    {
        [HideInInspector] _ColorMask("Color mask", Float) = 15
        _BaseColor("Color", Color) = (1, 1, 1, 0.5)
        [HideInInspector] _ShadowColor("Shadow Color", Color) = (0, 0, 0, 1)
        [HideInInspector] _Bands("Bands", Float) = 0
        [HideInInspector] _BandEdge("Band Edge", Float) = 0.02
        [HideInInspector] _LampStrength("Lamp Strength", Float) = 0
        [HideInInspector] _Intensity("Intensity", Float) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" }

        Pass
        {
            Name "ForwardTransparent"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha
            ColorMask [_ColorMask]
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing

            #include "ToonInput.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                return half4(_BaseColor.rgb * _AphaeTint.rgb, _BaseColor.a);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
