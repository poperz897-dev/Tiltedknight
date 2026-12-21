#!/usr/bin/env python3
"""Static wiring checks for the wall-camera projection path of world sprites.

This complements the browser/C# projection-math parity test; it does not compile
Unity shaders or replace a Play-mode visual test.
"""
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]

def read(path: str) -> str:
    return (ROOT / path).read_text(encoding="utf-8")

shader = read("Assets/Shaders/WorldPropTint.shader")
scatter = read("Assets/Scripts/Map/WorldPropScatter.cs")
rig = read("Assets/Scripts/Map/MapCameraRig.cs")
builder = read("Assets/Editor/MapSceneBuilder.cs")
controller = read("Assets/Scripts/Gameplay/GameController.cs")

checks = {
    "sprite shader includes the shared projection code":
        '#include "WorldProjection.cginc"' in shader,
    "sprite vertices use the mixed floor/wall projection":
        "TK_ProjectClip(world.xyz, _TKGroundY)" in shader,
    "sprite projection uses a per-object ground anchor":
        '_TKGroundY ("Ground anchor Y", Float) = 0' in shader,
    "regenerated props use the wall camera angle":
        "Quaternion.Euler(rig.wallPitch,0,0)" in scatter,
    "regenerated props always receive the projection material and anchor":
        "ApplyTint(sr,usedBaseFallback?p.id:p.baseId,p.baseId,go.transform.position.y)" in scatter,
    "baked props receive the projection material":
        "sr.sharedMaterial=propTintMaterial" in builder,
    "baked props receive their ground-height anchor":
        'propBlock.SetFloat("_TKGroundY",child.position.y)' in builder,
    "prop dragging performs screen-space projected hit testing":
        "ProjectedPropHit(child,sr,screenPosition,out depth)" in rig,
    "projected hit testing uses the shared world projection helper":
        "ProjectWorldToScreen(child.TransformPoint" in rig,
    "prop billboards follow wall pitch":
        "Quaternion q = Quaternion.Euler(wallPitch, 0f, 0f)" in rig,
    "moved and terrain-adjusted props refresh their ground anchor":
        "SetGroundAnchor(sprite,draggedProp.position.y)" in rig
        and "SetGroundAnchor(child.GetComponent<SpriteRenderer>(),p.y)" in rig,
    "user-imported props are registered with the projection path":
        "rig.ConfigurePropRenderer(sr)" in controller
        and "public void ConfigurePropRenderer(SpriteRenderer renderer)" in rig,
}

failed = [name for name, ok in checks.items() if not ok]
for name, ok in checks.items():
    print(("PASS" if ok else "FAIL") + ": " + name)
print(f"\n{len(checks) - len(failed)}/{len(checks)} world-prop projection wiring checks passed.")
raise SystemExit(1 if failed else 0)
