#ifndef TILTED_KNIGHT_WORLD_PROJECTION_INCLUDED
#define TILTED_KNIGHT_WORLD_PROJECTION_INCLUDED
float4x4 _TKFloorVP;
float4x4 _TKWallVP;
float _TKProjectIndependent;
float4 TK_ProjectClip(float3 worldPosition, float groundY)
{
    float4 floorPoint = mul(_TKFloorVP, float4(worldPosition, 1.0));
    if (_TKProjectIndependent < 0.5 || abs(worldPosition.y - groundY) < 0.000001) return floorPoint;
    float4 ground = float4(worldPosition.x, groundY, worldPosition.z, 1.0);
    float4 floorGround = mul(_TKFloorVP, ground);
    float4 wallPoint = mul(_TKWallVP, float4(worldPosition, 1.0));
    float4 wallGround = mul(_TKWallVP, ground);
    float3 ndc = floorGround.xyz / max(floorGround.w, 0.000001)
               + wallPoint.xyz / max(wallPoint.w, 0.000001)
               - wallGround.xyz / max(wallGround.w, 0.000001);
    return float4(ndc * floorGround.w, floorGround.w);
}
#endif
