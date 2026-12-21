#ifndef TILTED_KNIGHT_WORLD_PROJECTION_INCLUDED
#define TILTED_KNIGHT_WORLD_PROJECTION_INCLUDED
float4x4 _TKFloorVP;
float4x4 _TKWallVP;
float _TKProjectIndependent;

// WebPreview.pr() deliberately clamps camera depth to 0.3 instead of
// clipping vertices at the perspective near plane. Reproduce that behaviour
// in clip space so geometry crossing/behind a virtual camera is not sliced
// into large missing wedges by Unity's hardware near-plane clipping.
float TK_ProjectionDepth(float w)
{
    return max(w, 0.3);
}

float4 TK_ClampClipDepth(float4 clipPoint)
{
    float depth = TK_ProjectionDepth(clipPoint.w);
    if (clipPoint.w >= 0.3) return clipPoint;

    float2 ndc = clipPoint.xy / max(abs(clipPoint.w), 0.000001);
    // Keep the vertex inside the GPU depth range. The browser has no depth
    // buffer; a neutral mid-depth is the closest stable equivalent for the
    // browser's intentionally clamped, behind-camera projection.
    return float4(ndc * depth, depth * 0.5, depth);
}

float4 TK_ProjectClip(float3 worldPosition, float groundY)
{
    float4 floorPoint = mul(_TKFloorVP, float4(worldPosition, 1.0));
    if (_TKProjectIndependent < 0.5 || abs(worldPosition.y - groundY) < 0.000001)
        return TK_ClampClipDepth(floorPoint);

    float4 ground = float4(worldPosition.x, groundY, worldPosition.z, 1.0);
    float4 floorGround = mul(_TKFloorVP, ground);
    float4 wallPoint = mul(_TKWallVP, float4(worldPosition, 1.0));
    float4 wallGround = mul(_TKWallVP, ground);
    float3 ndc = floorGround.xyz / TK_ProjectionDepth(floorGround.w)
               + wallPoint.xyz / TK_ProjectionDepth(wallPoint.w)
               - wallGround.xyz / TK_ProjectionDepth(wallGround.w);
    float depth = TK_ProjectionDepth(floorGround.w);
    float4 mixedPoint = float4(ndc * depth, depth);
    return TK_ClampClipDepth(mixedPoint);
}
#endif
