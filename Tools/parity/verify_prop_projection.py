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
forest = read("Assets/Scripts/World/ForestGround.cs")
rig = read("Assets/Scripts/Map/MapCameraRig.cs")
builder = read("Assets/Editor/MapSceneBuilder.cs")
controller = read("Assets/Scripts/Gameplay/GameController.cs")
picker = read("Assets/Scripts/Gameplay/WindowsImagePicker.cs")
mob = read("Assets/Scripts/Gameplay/MobRenderer.cs")
walls = read("Assets/Scripts/Gameplay/WallRenderer.cs")
crumble = read("Assets/Scripts/Gameplay/CrumbleRenderer.cs")
turret = read("Assets/Scripts/Gameplay/TurretRenderer.cs")
player = read("Assets/Scripts/Gameplay/PlayerController.cs")
stone = read("Assets/Scripts/Gameplay/StoneFloorRenderer.cs")
project_color = read("Assets/Shaders/ProjectColor.shader")
project_texture = read("Assets/Shaders/ProjectTexture.shader")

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
    "prop dragging ray-tests sorted visible sprites on the floor-camera plane":
        "candidates.Sort((a, b) => b.sortingOrder.CompareTo(a.sortingOrder))" in rig
        and "foreach (SpriteRenderer sr in candidates)" in rig
        and "TryHitPropAlpha(sr, ray, out distance)" in rig
        and "new Plane(renderer.transform.forward,renderer.transform.position)" in rig,
    "prop dragging ignores transparent sprite pixels at the browser alpha threshold":
        "alpha[py*width+px]>40" in rig and "sprite.textureRect" in rig,
    "prop alpha masks are cached per texture and released with user-added images":
        "propAlphaMasks.TryGetValue(texture,out alpha)" in rig
        and "rig.ForgetPropAlpha(set.texture)" in controller,
    "baked prop texture import keeps alpha pixels readable":
        "ti.isReadable = true" in read("Assets/Editor/MapBakeImport.cs"),
    "cutout import enables readable pixel alpha when needed":
        "|| !ti.isReadable" in builder and "ti.isReadable=true" in builder,
    "props follow floor pitch independently of the wall angle":
        "Quaternion q = Quaternion.Euler(pitch, 0f, 0f)" in rig,
    "terrain height changes update prop foot positions without changing projection":
        "p.y = GroundElevation.YAt(p.x, p.z, cover)" in rig
        and "child.position = p" in rig,
    "non-forest props skip meadow shading exactly like browser p.nb":
        "if (ForestWeight(wx, wz) < .5) return 0;" in forest
        and "if(!PG.ref||p.nb)return im;" in read("WebPreview/index.html"),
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
    "image imports enforce encoded-size and decoded-pixel limits":
        "maxEncodedBytes = 64L * 1024L * 1024L" in controller
        and "maxTexturePixels = 33554432L" in controller
        and "texture.width > 8192 || texture.height > 8192" in controller,
    "wall meshes use the mixed-camera projection shader":
        'Shader.Find("TiltedKnight/ProjectColor")' in walls,
    "crumbled wall and debris meshes use the shared projected opaque material":
        "TKMaterials.Opaque()" in crumble,
    "turret geometry supplies per-vertex ground anchors to the projection shader":
        '"_TKUseVertexBaseY", 1f' in turret and "new Vector2(baseElevation, 0f)" in turret,
    "turret plinths and drums cull faces hidden from the wall camera":
        "if(cp.z<z0)side" in turret and "if(cp.z>z1)side" in turret
        and "if(cp.x<x0)side" in turret and "if(cp.x>x1)side" in turret
        and "if(!Facing(t,nx,nz))continue;" in turret,
    "turret barrels follow the browser's aim-dependent painter order":
        "bool barrelBehind=Math.Sin(t.a)>0;" in turret
        and "if(barrelBehind)Barrel(t);" in turret
        and "if(!barrelBehind)Barrel(t);" in turret,
    "turret barrel side faces are culled against the camera":
        "FacingAt(faceX,faceZ,faceNormals[i][0],faceNormals[i][1])" in turret,
    "turret stone seams, metal outlines and pulsing crystal glow are rendered":
        "ScreenOutline(q,mortar,1f)" in turret
        and "ScreenOutline(wedge,Rgba(40,24,10,.75),1f)" in turret
        and "Glow(F,(float)(.3+.06*pulse),.28f+.16f*(float)pulse)" in turret,
    "turret alpha shadows and crystal glow are not double-blended":
        "second reversed triangle" in turret
        and "t.Add(b); t.Add(b + i); t.Add(b + i + 1); }" in turret
        and "at_.Add(first);at_.Add(a);at_.Add(b);" in turret
        and "at_.Add(first);at_.Add(b);at_.Add(a);" not in turret,
    "turret rivets and hatch strokes retain browser screen-pixel sizing":
        "PixelsPerUnit(p,cr)" in turret
        and "Mathf.Max(half,1.6f/pixelsPerWorld)" in turret
        and "Mathf.Max(1f,pixelsPerWorld*.018f)" in turret
        and "ScreenLine(at(0,-.36)" in turret,
    "player pole/ring projection is anchored to local ground height":
        'Shader.Find("TiltedKnight/ProjectColor")' in player
        and 'projectionBlock.SetFloat("_TKGroundY", groundY)' in player,
    "stone-floor atlas uses the shared mixed-camera texture shader":
        'Shader.Find("TiltedKnight/ProjectTexture")' in stone,
    "standalone scene serializes the original stone and slime texture sheets":
        "public Texture2D tileAtlas" in controller
        and "stoneFloor.atlas = tileAtlas" in controller
        and 'Texture2D runtimeTileAtlas = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Extracted/Sheets/tile_atlas.png")' in builder
        and 'Texture2D runtimeMobSheet = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Extracted/Sheets/sprite_sheet.png")' in builder
        and "controller.tileAtlas = runtimeTileAtlas" in builder
        and "controller.mobSheet = runtimeMobSheet" in builder,
    "ProjectColor shader is serialized and initialized before runtime renderers":
        "public Shader projectColorShader" in controller
        and "[DefaultExecutionOrder(-10000)]" in controller
        and "TKMaterials.Initialize(projectColorShader)" in controller
        and 'controller.projectColorShader = runtimeProjectColorShader' in builder
        and 'AssetDatabase.LoadAssetAtPath<Shader>("Assets/Shaders/ProjectColor.shader")' in builder,
    "existing generated scenes are migrated to explicit runtime texture references":
        'sceneController.tileAtlas != tileAtlas' in builder
        and 'sceneController.mobSheet != mobSheet' in builder,
    "both world shaders call the shared mixed-camera projection function":
        "TK_ProjectClip" in project_color and "TK_ProjectClip" in project_texture,
}

failed = [name for name, ok in checks.items() if not ok]
for name, ok in checks.items():
    print(("PASS" if ok else "FAIL") + ": " + name)
print(f"\n{len(checks) - len(failed)}/{len(checks)} sprite/import wiring checks passed.")
raise SystemExit(1 if failed else 0)
