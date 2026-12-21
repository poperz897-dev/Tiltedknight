#!/usr/bin/env python3
"""Static wiring checks for browser-equivalent floor-facing sprite billboards.

The original preview draws props and slimes as screen-facing sprites anchored at
P(x, 0, z). Independent wall projection belongs to genuinely 3D geometry, not
these billboard images. This complements, but does not replace, Unity Play-mode
and visual checks.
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
picker = read("Assets/Scripts/Gameplay/WindowsImagePicker.cs")
mob = read("Assets/Scripts/Gameplay/MobRenderer.cs")

checks = {
    "tinted world-prop sprites use the ordinary camera-facing sprite projection":
        "o.vertex = UnityObjectToClipPos(v.vertex)" in shader
        and '#include "WorldProjection.cginc"' not in shader,
    "regenerated props rotate with the floor camera like browser drawProp()":
        "Quaternion.Euler(rig.pitch,0,0)" in scatter,
    "generated tint fallback retains the original recipe-only path":
        "void ApplyTint(SpriteRenderer renderer,string variantId,string baseId)" in scatter
        and "if(usedBaseFallback) ApplyTint(sr,p.id,p.baseId)" in scatter,
    "baked props are not assigned a wall-projection material":
        "sr.sharedMaterial=propTintMaterial" not in builder,
    "prop dragging ray-tests the same floor-camera billboard bounds":
        "Ray ray = cam.ScreenPointToRay(screenPosition)" in rig
        and "sr.bounds.IntersectRay(ray, out distance)" in rig,
    "props follow floor pitch independently of the wall angle":
        "Quaternion q = Quaternion.Euler(pitch, 0f, 0f)" in rig,
    "terrain height changes update prop foot positions without changing projection":
        "p.y = GroundElevation.YAt(p.x, p.z, cover)" in rig
        and "child.position = p" in rig,
    "user-imported props are floor-camera billboards":
        "Quaternion.Euler(rig.pitch, 0f, 0f)" in controller
        and "rig.ConfigurePropRenderer(sr)" not in controller,
    "mob sprites use the same floor-camera billboard basis as browser drawMob()":
        "Vector3 cr = cam.transform.right, cu = cam.transform.up, cf = cam.transform.forward" in mob,
    "mob painter depth ordering uses the browser's wall-camera position":
        "Vector3 cpos = rig != null ? rig.WallCameraPosition : cam.transform.position" in mob,
    "mob bodies use the normal sprite material rather than wall projection":
        'new Material(Shader.Find("Sprites/Default"))' in mob
        and "MakeProjectedTexture" not in mob,
    "mob contact shadows follow terrain elevation":
        "baseP.y + .004f" in mob,
    "standalone Windows exposes the native multi-select image picker":
        'WindowsImagePicker.Open("Add image prop")' in controller
        and "#if UNITY_STANDALONE_WIN && !UNITY_EDITOR" in picker
        and "OFN_ALLOWMULTISELECT" in picker,
    "non-Windows standalone builds have a documented import-folder fallback":
        'Application.persistentDataPath,"TiltedKnight","UserProps"' in controller,
    "user image loading runs in player builds, not only in the Unity Editor":
        "bool AddUserPropImageFromPath(string path)" in controller
        and "File.ReadAllBytes(path)" in controller
        and "LoadImage(bytes, false)" in controller,
}

failed = [name for name, ok in checks.items() if not ok]
for name, ok in checks.items():
    print(("PASS" if ok else "FAIL") + ": " + name)
print(f"\n{len(checks) - len(failed)}/{len(checks)} sprite/import wiring checks passed.")
raise SystemExit(1 if failed else 0)
