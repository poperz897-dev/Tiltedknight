#ifndef TILTED_KNIGHT_WORLD_PROJECTION_INCLUDED
#define TILTED_KNIGHT_WORLD_PROJECTION_INCLUDED

// Browser camera parameters: focus X/Z, camera distance, tan(vertical FOV / 2).
float4 _TKCameraParams;
// Floor pitch, wall pitch (radians), viewport aspect, independent-camera flag.
float4 _TKCameraAngles;
// GPU projection depth coefficients. XY projection is calculated directly below.
float4 _TKDepthProjection;

float3 TK_ProjectAt(float3 worldPosition, float angle)
{
    float s = sin(angle);
    float c = cos(angle);
    float cameraY = s * _TKCameraParams.z;
    float cameraZ = _TKCameraParams.y - c * _TKCameraParams.z;
    float dy = worldPosition.y - cameraY;
    float dz = worldPosition.z - cameraZ;

    // Match WebPreview.pr(): clamp camera depth instead of clipping geometry
    // against Unity's near plane.
    float depth = max(-dy * s + dz * c, 0.3);
    float vertical = dy * c + dz * s;
    float tanHalfFov = max(_TKCameraParams.w, 0.000001);
    float aspect = max(_TKCameraAngles.z, 0.000001);

    float ndcX = (worldPosition.x - _TKCameraParams.x) / (aspect * tanHalfFov * depth);
    float ndcY = vertical / (tanHalfFov * depth);
    return float3(ndcX, ndcY, depth);
}

float4 TK_ToClip(float3 projected)
{
    float depth = projected.z;
    // Keep the normal GPU depth ordering for all vertices, evaluating it at
    // the browser-clamped depth. This avoids near-plane clipping without
    // flattening the depth buffer.
    float clipZ = -_TKDepthProjection.x * depth + _TKDepthProjection.y;
    // Unity may invert render-target Y for the active graphics backend. Matrix-based
    // projection applies this platform correction automatically; our direct browser
    // projection must apply it explicitly or the entire map is vertically mirrored.
    float clipY = projected.y * _ProjectionParams.x * depth;
    return float4(projected.x * depth, clipY, clipZ, depth);
}

float4 TK_ProjectClip(float3 worldPosition, float groundY)
{
    float floorAngle = _TKCameraAngles.x;
    float wallAngle = _TKCameraAngles.y;

    // Linked angles are exactly Unity's own camera, which also draws the sprites.
    // Use it directly so ground, walls and sprites cannot drift or mirror apart.
    if (_TKCameraAngles.w < 0.5)
        return UnityWorldToClipPos(worldPosition);

    if (abs(worldPosition.y - groundY) < 0.000001)
        return TK_ToClip(TK_ProjectAt(worldPosition, floorAngle));

    // Browser P(): floor-camera position of the ground anchor plus the
    // wall-camera vertical displacement from that same anchor.
    float3 ground = float3(worldPosition.x, groundY, worldPosition.z);
    float3 floorBase = TK_ProjectAt(ground, floorAngle);
    float3 wallPoint = TK_ProjectAt(worldPosition, wallAngle);
    float3 wallBase = TK_ProjectAt(ground, wallAngle);
    float3 mixed = float3(
        floorBase.xy + wallPoint.xy - wallBase.xy,
        floorBase.z);
    return TK_ToClip(mixed);
}
#endif
