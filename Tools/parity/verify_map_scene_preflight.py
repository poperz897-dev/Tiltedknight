#!/usr/bin/env python3
"""Verify the map scene builder rejects incomplete source data before replacing TK_Map."""
from __future__ import annotations

import json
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
    covered = bytearray(width * height)
    low_count = high_count = 0

    for tier in data.get("tiers", []):
        name = tier.get("name", "")
        for tile in tier.get("files", []):
            size = float(tile.get("size", 0))
            px, pz = float(tile.get("x0", 0)), float(tile.get("z0", 0))
            if name == "low":
                low_count += 1
                ix, iz, side = round(px - x0), round(pz - z0), round(size)
                if (abs(px - (x0 + ix)) > 1e-5 or abs(pz - (z0 + iz)) > 1e-5
                        or abs(size - side) > 1e-5 or side <= 0
                        or ix < 0 or iz < 0 or ix + side > width or iz + side > height):
                    errors.append(f"Low tile {tile.get('file')} is not aligned to the map grid.")
                    continue
                for z in range(iz, iz + side):
                    start = z * width + ix
                    for x in range(side):
                        index = start + x
                        if covered[index]:
                            errors.append(f"Low tiles overlap at ({x + ix + x0},{z + z0}).")
                        covered[index] = 1
            else:
                high_count += 1
                if px < x0 or pz < z0 or px + size > x0 + width or pz + size > z0 + height:
                    errors.append(f"High tile {tile.get('file')} extends beyond the world bounds.")

    missing = covered.count(0)
    if low_count == 0 or missing:
        errors.append(f"Low tier leaves {missing} of {width * height} world cells uncovered.")
    if high_count == 0:
        errors.append("High-detail tier has no ground tiles.")

    # Verify the source code enforces the same checks before it opens a replacement scene.
    validate_pos = builder.find("static Dictionary<string,Sprite> ValidateMapInputs")
    build_pos = builder.find("static void Build(bool interactive)")
    parse_pos = builder.find("var data = JsonUtility.FromJson<MapData>")
    preflight_pos = builder.find("Dictionary<string,Sprite> sourceSprites = ValidateMapInputs(data);")
    new_scene_pos = builder.find("EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);")
    if min(validate_pos, build_pos, parse_pos, preflight_pos, new_scene_pos) < 0:
        errors.append("MapSceneBuilder is missing the preflight or scene-build call.")
    elif not (build_pos < parse_pos < preflight_pos < new_scene_pos):
        errors.append("Map input preflight must run after JSON parsing and before NewScene().")

    required = (
        'AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Data/ForestClearingBake.json")',
        'AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Data/ForestRefBake.json")',
    )
    if any(check not in builder for check in required):
        errors.append("Both required forest-bake assets must be checked.")
    for message in (
        "Required Assets/Data/ForestClearingBake.json is missing.",
        "Required Assets/Data/ForestRefBake.json is missing.",
        "Required Assets/Art/Extracted/Sheets/tile_atlas.png is missing",
        "Required Assets/Art/Extracted/Sheets/sprite_sheet.png is missing",
        "Required Assets/Shaders/ProjectColor.shader is missing",
        "Missing browser cutout source image",
        "Ground image disappeared after preflight",
        "Validated prop source disappeared",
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
    auto_start = builder.find('string key = "TK_MapAutoBuild_v1_"')
    auto_end = builder.find("static bool MigrateExistingGeneratedScene()", auto_start)
    auto_block = builder[auto_start:auto_end] if auto_start >= 0 and auto_end > auto_start else ""
    if not auto_block or not (
            auto_block.find("Build(false);") >= 0
            and auto_block.find('if (File.Exists(Path.Combine(ProjectRoot, ScenePath)))') > auto_block.find("Build(false);")
            and "EditorPrefs.DeleteKey(key);" in auto_block):
        errors.append("Failed first-import scene generation must remain retryable after git lfs pull.")
    if 'if (!EditorSceneManager.SaveScene(scene, ScenePath))' not in builder:
        errors.append("The map builder must treat a failed scene save as a failed build.")
    if 'if(sprite==null)continue;' in builder:
        errors.append("The extra browser cutout catalogue must not silently omit missing sprites.")

    print(f"Checked {low_count} low-tier tiles covering {width * height - missing}/{width * height} world cells "
          f"and {high_count} high-tier tiles.")
    print(f"Checked {len(data.get('types', []))} prop types and {len(data.get('props', []))} fixed placements.")
    if errors:
        for error in errors:
            print("FAIL: " + error)
        raise SystemExit(1)
    print("PASS: map coverage and pre-scene fail-fast source validation are consistent.")


if __name__ == "__main__":
    main()
