#!/usr/bin/env python3
"""Verify complete map-bake coverage and fail-fast Unity scene source validation."""
from __future__ import annotations

import json
import math
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]


def main() -> None:
    data = json.loads((ROOT / "Assets/MapBake/WorldProps.json").read_text(encoding="utf-8"))
    builder = (ROOT / "Assets/Editor/MapSceneBuilder.cs").read_text(encoding="utf-8")
    errors: list[str] = []

    map_data = data.get("map") or {}
    width, height = int(map_data.get("W", 0)), int(map_data.get("H", 0))
    x0, z0 = int(map_data.get("X0", 0)), int(map_data.get("Z0", 0))
    if width <= 0 or height <= 0:
        errors.append("WorldProps.json has invalid world dimensions.")

    covered_low = bytearray(width * height)
    covered_high = bytearray(width * height)
    tier_names: set[str] = set()
    low_count = high_count = 0
    high_area = 0
    high_min_x, high_min_z = width, height
    high_max_x = high_max_z = 0

    for tier in data.get("tiers", []):
        name = tier.get("name", "")
        if name in tier_names or name not in ("low", "hi"):
            errors.append(f"Duplicate or unknown ground tier: {name!r}.")
        tier_names.add(name)
        for tile in tier.get("files", []):
            size = float(tile.get("size", 0))
            px, pz = float(tile.get("x0", 0)), float(tile.get("z0", 0))
            ix, iz, side = round(px - x0), round(pz - z0), round(size)
            if (not all(math.isfinite(v) for v in (size, px, pz))
                    or abs(px - (x0 + ix)) > 1e-5
                    or abs(pz - (z0 + iz)) > 1e-5
                    or abs(size - side) > 1e-5 or side <= 0
                    or ix < 0 or iz < 0 or ix + side > width or iz + side > height):
                errors.append(f"{name} tile {tile.get('file')} is not aligned to the map grid.")
                continue

            if name == "low":
                low_count += 1
                target = covered_low
            elif name == "hi":
                high_count += 1
                target = covered_high
                high_area += side * side
                high_min_x = min(high_min_x, ix)
                high_min_z = min(high_min_z, iz)
                high_max_x = max(high_max_x, ix + side)
                high_max_z = max(high_max_z, iz + side)
            else:
                continue

            for z in range(iz, iz + side):
                row = z * width + ix
                for x in range(side):
                    index = row + x
                    if target[index]:
                        errors.append(f"{name} tiles overlap at ({x + ix + x0},{z + z0}).")
                    target[index] = 1

    missing_low = covered_low.count(0)
    covered_hi = covered_high.count(1)
    high_bounds_area = (high_max_x - high_min_x) * (high_max_z - high_min_z)
    if tier_names != {"low", "hi"}:
        errors.append("WorldProps.json must contain one low tier and one high tier.")
    if low_count != 25 or missing_low:
        errors.append(f"Low tier must contain 25 tiles and cover all map cells; found {low_count} tiles and {missing_low} uncovered cells.")
    if (high_count != 9 or high_bounds_area <= 0
            or high_area != high_bounds_area or covered_hi != high_bounds_area):
        errors.append(f"High tier must be a complete, non-overlapping 3x3 region; found {high_count} tiles, area {high_area}, coverage {covered_hi}, bounds area {high_bounds_area}.")

    cam = data.get("cam") or {}
    spawn = data.get("spawn") or {}
    show = data.get("show") or {}
    jumps = data.get("jumps") or []
    numeric_fields = (
        [cam.get(k) for k in ("floor", "fov", "dist", "lookZ")]
        + [spawn.get(k) for k in ("x", "z", "r")]
        + [show.get(k) for k in ("x", "z", "r")]
    )
    if any(v is None or not isinstance(v, (int, float)) or not math.isfinite(v) for v in numeric_fields):
        errors.append("Camera, spawn or grove values contain non-finite numeric data.")
    if len(jumps) != 5 or any(
        not j or not j.get("name")
        or not isinstance(j.get("x"), (int, float))
        or not isinstance(j.get("z"), (int, float))
        or not math.isfinite(j["x"]) or not math.isfinite(j["z"])
        for j in jumps
    ):
        errors.append("WorldProps.json must contain five valid biome jump points.")

    # Verify that source validation happens before the editor destroys the current scene.
    build_pos = builder.find("static void Build(bool interactive)")
    parse_pos = builder.find("var data = JsonUtility.FromJson<MapData>")
    preflight_pos = builder.find("Dictionary<string,Sprite> sourceSprites = ValidateMapInputs(data);")
    new_scene_pos = builder.find("EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);")
    if min(build_pos, parse_pos, preflight_pos, new_scene_pos) < 0:
        errors.append("MapSceneBuilder is missing the preflight or scene-build call.")
    elif not (build_pos < parse_pos < preflight_pos < new_scene_pos):
        errors.append("Map input preflight must run after JSON parsing and before NewScene().")

    required = (
        'AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Data/ForestClearingBake.json")',
        'AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Data/ForestRefBake.json")',
        'AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Extracted/Sheets/tile_atlas.png")',
        'AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Extracted/Sheets/sprite_sheet.png")',
        'AssetDatabase.LoadAssetAtPath<Shader>("Assets/Shaders/ProjectColor.shader")',
        'AssetDatabase.LoadAssetAtPath<Shader>("Assets/Shaders/ProjectTexture.shader")',
        'AssetDatabase.LoadAssetAtPath<Shader>("Assets/Shaders/ProjectTransparentTexture.shader")',
        'AssetDatabase.LoadAssetAtPath<Shader>("Assets/Shaders/WorldPropTint.shader")',
    )
    if any(check not in builder for check in required):
        errors.append("A required ground bake, texture sheet or shader asset is not preflighted.")

    for message in (
        "Required Assets/Data/ForestClearingBake.json is missing.",
        "Required Assets/Data/ForestRefBake.json is missing.",
        "Required Assets/Art/Extracted/Sheets/tile_atlas.png is missing",
        "Required Assets/Art/Extracted/Sheets/sprite_sheet.png is missing",
        "Required Assets/Shaders/ProjectColor.shader is missing",
        "Required Assets/Shaders/ProjectTexture.shader is missing",
        "Required Assets/Shaders/ProjectTransparentTexture.shader is missing",
        "Required Assets/Shaders/WorldPropTint.shader is missing",
        "WorldProps.json must contain exactly two ground tiers",
        "WorldProps.json must contain one jump point for every biome",
        "WorldProps.json contains invalid spawn or grove coordinates",
        "scatter footprint for prop type",
        "invalid coordinates, scale, shadow or tint data",
        "Missing browser cutout source image",
        "Ground image disappeared after preflight",
        "Validated prop source disappeared",
        "High-detail ground tiles overlap at world tile",
        "Ground detail tiles must contain 25 base chunks and a complete non-overlapping 3x3 high-detail region",
        'placed != data.props.Length',
    ):
        if message not in builder:
            errors.append(f"Scene builder is missing fail-fast validation: {message}")

    if "groundMissing > 0" in builder or "skipped > 0" in builder or "(SKIPPED " in builder:
        errors.append("Scene builder still contains silent missing-tile/prop skip reporting.")
    if "live.plateBake = plateBake;" not in builder or "live.refBake = refBake;" not in builder:
        errors.append("The live-ground component must receive the already validated forest bakes.")
    if "foreach (var cutout in BrowserCutouts)" not in builder:
        errors.append("Every optional biome cutout must be validated before the scene is replaced.")
    if 'if(sprite==null)continue;' in builder:
        errors.append("The extra browser cutout catalogue must not silently omit missing sprites.")

    auto_start = builder.find('string key = "TK_MapAutoBuild_v1_"')
    auto_end = builder.find("static bool MigrateExistingGeneratedScene()", auto_start)
    auto_block = builder[auto_start:auto_end] if auto_start >= 0 and auto_end > auto_start else ""
    if not auto_block or not (
        auto_block.find("Build(false);") >= 0
        and auto_block.find('if (File.Exists(Path.Combine(ProjectRoot, ScenePath)))') > auto_block.find("Build(false);")
        and "EditorPrefs.DeleteKey(key);" in auto_block
    ):
        errors.append("Failed first-import scene generation must remain retryable after git lfs pull.")
    if 'if (!EditorSceneManager.SaveScene(scene, ScenePath))' not in builder:
        errors.append("The map builder must treat a failed scene save as a failed build.")
    if "float.IsNaN(data.cam.lookZ) || float.IsInfinity(data.cam.lookZ)" not in builder:
        errors.append("The full camera record must be checked for non-finite values.")
    if "TK_MapVisualFix_v15_" not in builder:
        errors.append("Existing generated scenes must run the current source-reference migration.")
    if not ("MoveGameObjectToScene(" in builder and "shadowRootObject, scene);" in builder):
        errors.append("A contact-shadow root created during additive migration must be moved into TK_Map.")
    migration_start = builder.find("static bool MigrateExistingGeneratedScene()")
    migration_end = builder.find("static void Build(bool interactive)", migration_start)
    migration = builder[migration_start:migration_end] if migration_start >= 0 and migration_end > migration_start else ""
    if not (
        "EditorBuildSettings.scenes" in migration
        and "new EditorBuildSettingsScene(ScenePath, true)" in migration
        and "if (!sceneInBuild)" in migration
    ):
        errors.append("Existing generated map scenes must be enabled in Unity Build Settings during migration.")
    scatter_restore = (
        "sceneRig.shadowRoot != sceneShadowRoot" in migration
        and "sceneScatter.shadowRoot=sceneShadowRoot" in migration
        and "sceneScatter.shadowMaterial=runtimeShadowMaterial" in migration
        and "sceneScatter.shadowMesh=runtimeShadowMesh" in migration
        and "sceneScatter.tintMaterial=runtimeTintMaterial" in migration
        and "GetPropTintMaterial()" in migration
    )
    if not scatter_restore:
        errors.append("Existing generated map scenes must restore the complete runtime prop-scatter roots and materials.")

    print(f"Checked {low_count} low-tier tiles covering {width * height - missing_low}/{width * height} world cells "
          f"and {high_count} high-tier tiles covering {covered_hi}/{high_bounds_area} cells.")
    print(f"Checked {len(data.get('types', []))} prop types and {len(data.get('props', []))} fixed placements.")
    if errors:
        for error in errors:
            print("FAIL: " + error)
        raise SystemExit(1)
    print("PASS: map coverage and pre-scene fail-fast source validation are consistent.")


if __name__ == "__main__":
    main()
