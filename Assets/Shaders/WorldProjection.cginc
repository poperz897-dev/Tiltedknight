#ifndef TILTED_KNIGHT_WORLD_PROJECTION_INCLUDED
#define TILTED_KNIGHT_WORLD_PROJECTION_INCLUDED
float4x4 _TKFloorVP;
float4x4 _TKWallVP;
float _TKProjectIndependent;

// Preserve the sign of clip W. max(w, epsilon) is incorrect for points
// behind either virtual camera: it turns a negative perspective divisor
// into a tiny positive number and sends the vertex thousands of screen
// widths away, visibly slicing tall props and terrain during mixed projection.
float TK_SafePerspectiveW(float w)
{
    if (abs(w) >= 0.000001) return w;
    return w < 0.0 ? -0.000001 : 0.000001;
}

float4 TK_ProjectClip(float3 worldPosition, float groundY)
{
    float4 floorPoint = mul(_TKFloorVP, float4(worldPosition, 1.0));
    if (_TKProjectIndependent < 0.5 || abs(worldPosition.y - groundY) < 0.000001) return floorPoint;
    float4 ground = float4(worldPosition.x, groundY, worldPosition.z, 1.0);
    float4 floorGround = mul(_TKFloorVP, ground);
    float4 wallPoint = mul(_TKWallVP, float4(worldPosition, 1.0));
    float4 wallGround = mul(_TKWallVP, ground);
    float3 ndc = floorGround.xyz / TK_SafePerspectiveW(floorGround.w)
               + wallPoint.xyz / TK_SafePerspectiveW(wallPoint.w)
               - wallGround.xyz / TK_SafePerspectiveW(wallGround.w);
    return float4(ndc * floorGround.w, floorGround.w);
}
#endif
