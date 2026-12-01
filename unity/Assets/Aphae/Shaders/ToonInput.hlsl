#ifndef APHAE_TOON_INPUT_INCLUDED
#define APHAE_TOON_INPUT_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

// One per-material buffer shared by every pass, so the SRP batcher can batch them.
CBUFFER_START(UnityPerMaterial)
    half4 _BaseColor;
    half4 _ShadowColor;
    half _Bands;
    half _BandEdge;
    half _LampStrength;
    half _Intensity;
CBUFFER_END

// Day/night tint, set once per frame for the whole scene (linear RGB).
float4 _AphaeTint;

#endif
