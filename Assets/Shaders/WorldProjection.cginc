#ifndef TILTED_KNIGHT_WORLD_PROJECTION_INCLUDED
#define TILTED_KNIGHT_WORLD_PROJECTION_INCLUDED
float4x4 _TKFloorVP;
float4x4 _TKWallVP;
float _TKProjectIndependent;
float4 TK_ProjectClip(float3 worldPosition)
{
    float4 floorPoint = mul(_TKFloorVP, float4(worldPosition, 1.0));
    if (_TKProjectIndependent < 0.5 || abs(worldPosition.y) < 0.000001) return floorPoint;
    float4 ground = float4(worldPosition.x, 0.0, worldPosition.z, 1.0);
    float4 floorGround = mul(_TKFloorVP, ground);
    float4 wallPoint = mul(_TKWallVP, float4(worldPosition, 1.0));
    float4 wallGround = mul(_TKWallVP, ground);
    float2 ndc = floorGround.xy / max(floorGround.w, 0.000001)
               + wallPoint.xy / max(wallPoint.w, 0.000001)
               - wallGround.xy / max(wallGround.w, 0.000001);
    floorPoint.xy = ndc * floorPoint.w;
    return floorPoint;
}
#endif
