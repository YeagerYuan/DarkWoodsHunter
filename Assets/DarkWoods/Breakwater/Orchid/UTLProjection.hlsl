#ifndef DARKWOODS_UTL_PROJECTION_INCLUDED
#define DARKWOODS_UTL_PROJECTION_INCLUDED

// Use the same lens for the two view-model materials across levels.
// Preserve the vertical framing above 16:9 and leave the world camera alone.
float4 UTLPositionCS(float3 positionWS)
{
    float4 clip = TransformWorldToHClip(positionWS);
    #if defined(_UTL_VIEW)
        float aspect = abs(UNITY_MATRIX_P._m11 / UNITY_MATRIX_P._m00);
        float focal = min(1.0, (16.0 / 9.0) / aspect) / tan(radians(39.0));
        clip.xy *= focal / abs(UNITY_MATRIX_P._m00);
    #endif
    return clip;
}
#endif
