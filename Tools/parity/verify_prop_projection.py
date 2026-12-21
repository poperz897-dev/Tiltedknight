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
picker = read("Assets/Scripts/Gameplay/WindowsImagePicker.cs")
mob = read("Assets/Scripts/Gameplay/MobRenderer.cs")
project_texture = read("Assets/Shaders/ProjectTexture.shader")
project_color = read("Assets/Shaders/ProjectColor.shader")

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
    "standalone Windows exposes the native multi-select image picker":
        "WindowsImagePicker.Open(\"Add image prop\")" in controller
        and "#if UNITY_STANDALONE_WIN && !UNITY_EDITOR" in picker
        and "OFN_ALLOWMULTISELECT" in picker,
    "non-Windows standalone builds have a documented import-folder fallback":
        "Application.persistentDataPath,\"TiltedKnight\",\"UserProps\"" in controller,
    "user image loading runs in player builds, not only in the Unity Editor":
        "bool AddUserPropImageFromPath(string path)" in controller
        and "File.ReadAllBytes(path)" in controller
        and "LoadImage(bytes, false)" in controller,
    "mob billboard material uses the projection-aware texture shader":
        'Shader.Find("TiltedKnight/ProjectTexture")' in mob,
    "mob body and hurt-flash meshes carry per-vertex ground anchors":
        "BaseYs(bgy,baseP.y,4)" in mob and "BaseYs(fgy,baseP.y,4)" in mob,
    "mob health bars and contact shadows carry ground anchors":
        "BaseYs(hgy,baseP.y,4)" in mob and "BaseYs(sgy,baseP.y,21)" in mob,
    "mob render meshes upload per-vertex ground anchors":
        "m.SetUVs(1,baseY)" in mob,
    "projected texture shader reads per-vertex ground anchors":
        "float2 baseY : TEXCOORD1" in project_texture
        and "v.baseY.x" in project_texture,
    "projected colour shader supports per-vertex ground anchors":
        "float2 baseY : TEXCOORD1" in project_color
        and "v.baseY.x" in project_color,
}

failed = [name for name, ok in checks.items() if not ok]
for name, ok in checks.items():
    print(("PASS" if ok else "FAIL") + ": " + name)
print(f"\n{len(checks) - len(failed)}/{len(checks)} world-prop projection wiring checks passed.")
raise SystemExit(1 if failed else 0)
