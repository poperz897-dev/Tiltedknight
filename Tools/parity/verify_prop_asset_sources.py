#!/usr/bin/env python3
"""Verify Unity uses the exact WebPreview prop art with matching bake dimensions."""
from __future__ import annotations

import json
import struct
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]


def png_size(path: Path) -> tuple[int, int]:
    data = path.read_bytes()
    if data[:8] != b"\x89PNG\r\n\x1a\n" or data[12:16] != b"IHDR":
        raise AssertionError(f"Not a PNG with an IHDR header: {path}")
    return struct.unpack(">II", data[16:24])


def main() -> None:
    data = json.loads((ROOT / "Assets/MapBake/WorldProps.json").read_text(encoding="utf-8"))
    failures: list[str] = []
    checked = 0

    for prop in data.get("types", []):
        if not prop or not prop.get("id"):
            continue
        name = prop["id"]
        cutout = ROOT / "Assets/Art/world/cutouts" / f"{name}.png"
        art_prop = ROOT / "Assets/Art/props" / f"{name}.png"

        # MapSceneBuilder.LoadPropSprite prefers the BrowserCutouts collection,
        # then the identical WebPreview art-props copy, then the extracted LFS bake.
        if cutout.is_file():
            unity_path = cutout
            web_path = ROOT / "WebPreview/assets/world/cutouts" / f"{name}.png"
        elif art_prop.is_file():
            unity_path = art_prop
            web_path = ROOT / "WebPreview/assets/props" / f"{name}.png"
        else:
            continue

        checked += 1
        if not web_path.is_file():
            failures.append(f"{name}: matching WebPreview source is missing ({web_path.relative_to(ROOT)})")
            continue
        if unity_path.read_bytes() != web_path.read_bytes():
            failures.append(f"{name}: Unity and WebPreview source PNG bytes differ")
        expected = (int(prop["w"]), int(prop["h"]))
        actual = png_size(unity_path)
        if actual != expected:
            failures.append(f"{name}: WorldProps.json says {expected}, source PNG is {actual}")

    builder = (ROOT / "Assets/Editor/MapSceneBuilder.cs").read_text(encoding="utf-8")
    importer = (ROOT / "Assets/Editor/MapBakeImport.cs").read_text(encoding="utf-8")
    if 'LoadArtSprite("Assets/Art/props/"+id+".png",ay)' not in builder:
        failures.append("MapSceneBuilder does not prefer the exact Assets/Art/props source")
    if "Sprite sourceProp=LoadArtSprite" not in builder:
        failures.append("MapSceneBuilder does not resolve source art before Assets/MapBake/Props")
    if 'assetPath.StartsWith("Assets/Art/props/")' not in importer:
        failures.append("MapBakeImport does not import Assets/Art/props as sprites")
    if "SpriteMeshType.FullRect" not in importer:
        failures.append("Prop import no longer preserves the complete PNG rectangle")
    if "spritePivot = new Vector2(0.5f, 1f - AyOf" not in importer:
        failures.append("Prop import no longer uses the WorldProps.json ground-contact anchor")
    if "TK_MapVisualFix_v16_" not in builder:
        failures.append("Existing generated scenes will not run the canonical-art migration")

    print(f"Verified {checked} prop source images against WebPreview and WorldProps.json.")
    if failures:
        for failure in failures:
            print("FAIL: " + failure)
        raise SystemExit(1)
    print("PASS: prop source bytes, dimensions, import rectangles and scene migration match.")


if __name__ == "__main__":
    main()
