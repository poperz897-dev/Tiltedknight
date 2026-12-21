#ifndef TILTED_KNIGHT_WORLD_PROJECTION_INCLUDED
#define TILTED_KNIGHT_WORLD_PROJECTION_INCLUDED
float4x4 _TKFloorVP;
float4x4 _TKWallVP;
float _TKProjectIndependent;

// WebPreview.pr() clamps camera depth to 0.3 rather than clipping vertices
// at the perspective near plane. Keep projected X/Y and replace only clip W
// and depth for vertices inside/behind that virtual-camera threshold.
float TK_ProjectionDepth(float w)
{
    return max(w, 0.3);
}

float4 TK_ClampClipDepth(float4 clipPoint)
{
    if (clipPoint.w >= 0.3) return clipPoint;
    float depth = 0.3;
    // clipPoint.xy already contains the perspective numerator. Keeping it
    // unchanged while setting W=0.3 exactly matches x/z and y/z clamping.
    // Use a neutral depth value because the browser renderer has no Z buffer.
    return float4(clipPoint.xy, depth * 0.5, depth);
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
