// Shared by everything that belongs to the snowstorm. StormWeather fills these in every frame.
#ifndef SNOWROYALE_STORM
#define SNOWROYALE_STORM

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

float4 _StormCircle; // Middle of the safe circle (x and z), its radius, and how hard it blows: 0 to 1.
float4 _StormEye;    // The spot the camera looks at, and how deep in the storm your fighter is: 0 to 1.
float4 _StormMe;     // Your fighter.
float4 _StormWind;   // Metres the wind has blown so far, for three directions.

/// Metres outside the safe circle. Below zero is safe.
float Outside(float2 at) { return distance(at, _StormCircle.xy) - _StormCircle.z; }

#endif
