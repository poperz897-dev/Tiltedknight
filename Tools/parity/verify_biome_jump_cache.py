#!/usr/bin/env python3
"""Verify the biome navigation cache and thresholds mirror WebPreview."""
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]


def read(path: str) -> str:
    return (ROOT / path).read_text(encoding="utf-8")


browser = read("WebPreview/assets/world/biomes.js")
unity = read("Assets/Scripts/World/BiomeWorld.cs")

browser_spots_start = browser.index("let _tpSpots=null")
browser_spots_end = browser.index("function tpBiome", browser_spots_start)
browser_spots = browser[browser_spots_start:browser_spots_end]
setter_start = unity.index("public static void SetSeed(int seed)")
setter_end = unity.index("}", setter_start)
setter = unity[setter_start:setter_end]
jump_start = unity.index("public static void BiomeJumpPoint")
jump_end = unity.index("// ---------------- painted snow", jump_start)
jump = unity[jump_start:jump_end]

checks = {
    "browser jump spots are computed once and returned from a persistent cache":
        "if(_tpSpots)return _tpSpots;" in browser_spots
        and "_tpSpots=sum.map" in browser_spots,
    "Unity preserves the same jump-point cache when the ground seed changes":
        "biomeJumpPoints = null" not in setter
        and "static double[][] biomeJumpPoints;" in unity,
    "browser uses the exact .97 full-interior threshold":
        "if(_BW[b]>.97)" in browser_spots,
    "Unity uses the same threshold without float truncation":
        "if (weights[best] > .97)" in jump
        and "(float)weights[best]" not in jump,
    "browser ranks candidate jump spots using the unrounded biome weight":
        "const sc=_BW[i]-Math.hypot(dx,dz)*.002" in browser_spots,
    "Unity ranks candidate jump spots using the unrounded biome weight":
        "double score = weights[b] - Math.Sqrt(dx * dx + dz * dz) * .002;" in jump
        and "(float)weights[b]" not in jump,
}

failed = [name for name, ok in checks.items() if not ok]
for name, ok in checks.items():
    print(("PASS" if ok else "FAIL") + ": " + name)
print(f"\n{len(checks) - len(failed)}/{len(checks)} biome jump-cache checks passed.")
raise SystemExit(1 if failed else 0)
