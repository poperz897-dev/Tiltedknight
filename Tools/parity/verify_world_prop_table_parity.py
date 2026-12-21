#!/usr/bin/env python3
"""Compare the browser world-prop catalogue with the Unity scatter port."""
from __future__ import annotations

import re
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]


def read(path: str) -> str:
    return (ROOT / path).read_text(encoding="utf-8")


def number(value: str) -> float:
    return float(value.strip().rstrip("fF"))


def key_rows(rows):
    return sorted(rows, key=lambda row: tuple(str(v) for v in row))


browser = read("WebPreview/assets/world/props_world.js")
browser_world = browser
browser_index = read("WebPreview/index.html")
unity = read("Assets/Scripts/Map/WorldPropScatter.cs")
errors: list[str] = []

# All biome choices: asset ID, optional tint recipe, scale, relative weight, footprint.
js_table = browser.split("const WP_TABLE={", 1)[1].split("// small hand-placed scenes", 1)[0]
cs_table = unity.split("static readonly Choice[][] Tables={", 1)[1].split("static readonly SceneItem[][][] Poi=", 1)[0]
tree_k_match = re.search(r"const WP_TREE_K=([0-9.]+)", browser)
cs_tree_k_match = re.search(r"TreeK=([0-9.]+)", unity)
tree_k = number(tree_k_match.group(1)) if tree_k_match else None
cs_tree_k = number(cs_tree_k_match.group(1)) if cs_tree_k_match else None
if tree_k is None or cs_tree_k is None or tree_k != cs_tree_k:
    errors.append("Tree scale constant differs between browser and Unity.")
js_choices = []
for m in re.finditer(r"\['([^']+)',(null|'[^']+'),([^,]+),([^,]+),([^\]]+)\]", js_table):
    scale = m.group(3).strip()
    if scale == "WP_TREE_K":
        if tree_k is None:
            errors.append("Browser WP_TREE_K constant is missing.")
            continue
        scale = str(tree_k)
    js_choices.append((m.group(1), "" if m.group(2) == "null" else m.group(2)[1:-1],
                       number(scale), number(m.group(4)), number(m.group(5))))
cs_choices = []
for m in re.finditer(r'new Choice\("([^"]+)",([^,]+),([^,]+),([^,\)]+)(?:,"([^"]+)")?\)', cs_table):
    scale = m.group(2).strip()
    if scale == "TreeK":
        if cs_tree_k is None:
            errors.append("Unity TreeK constant is missing.")
            continue
        scale = str(cs_tree_k)
    cs_choices.append((m.group(1), m.group(5) or "", number(scale), number(m.group(3)), number(m.group(4))))
if key_rows(js_choices) != key_rows(cs_choices):
    errors.append(f"Biome choice tables differ (browser {len(js_choices)}, Unity {len(cs_choices)}).")

# Hand-authored biome scenes/POIs.
js_poi = browser.split("const WP_POI={", 1)[1].split("const WP_CAP=", 1)[0]
cs_poi = unity.split("static readonly SceneItem[][][] Poi=", 1)[1].split("static readonly Dictionary<string,int> Caps=", 1)[0]
js_items = [(m.group(1), number(m.group(2)), number(m.group(3)), number(m.group(4)), m.group(5) or "")
            for m in re.finditer(r"\['([^']+)',([^,]+),([^,]+),([^,\]]+)(?:,'([^']+)')?\]", js_poi)]
cs_items = [(m.group(1), number(m.group(2)), number(m.group(3)), number(m.group(4)), m.group(5) or "")
            for m in re.finditer(r'new SceneItem\("([^"]+)",([^,]+),([^,]+),([^,\)]+)(?:,"([^"]+)")?\)', cs_poi)]
if key_rows(js_items) != key_rows(cs_items):
    errors.append(f"Biome POI tables differ (browser {len(js_items)}, Unity {len(cs_items)}).")

# Relative density, asset population caps, and the cutout scale multiplier.
js_density_block = browser.split("const WP={", 1)[1].split("};", 1)[0]
js_density = {int(k): number(v) for k, v in re.findall(r"(\d+):([0-9.]+)", js_density_block)}
cs_density_block = unity.split("static readonly double[] Density={", 1)[1].split("};", 1)[0]
cs_density = [number(v) for v in re.findall(r"[0-9.]+", cs_density_block)]
if js_density != {i: value for i, value in enumerate(cs_density)}:
    errors.append("Biome density weights differ.")
# Browser biome weights are JavaScript doubles. Do not truncate them to float
# during either density gating or the cumulative biome-choice threshold.
if "density+=biomeWeights[b]*Density[b];" not in unity:
    errors.append("Biome density gate must accumulate weights in double precision.")
if "accum+=biomeWeights[b];" not in unity or "(float)biomeWeights[b]" in unity:
    errors.append("Biome selection must accumulate weights in double precision.")
js_caps_block = browser.split("const WP_CAP={", 1)[1].split("};", 1)[0]
js_caps = {k: int(v) for k, v in re.findall(r"([A-Za-z0-9_]+):([0-9]+)", js_caps_block) if k != "_"}
cs_caps_block = unity.split("static readonly Dictionary<string,int> Caps=", 1)[1].split("};", 1)[0]
cs_caps = {k: int(v) for k, v in re.findall(r'\{"([^"]+)",([0-9]+)\}', cs_caps_block)}
if js_caps != cs_caps:
    errors.append("Per-sprite world population caps differ.")
cut_scale_match = re.search(r"const WP_CUT_SCALE=([0-9.]+)", browser)
cs_scale_match = re.search(r"CutoutScale=([0-9.]+)", unity)
if not cut_scale_match or not cs_scale_match or number(cut_scale_match.group(1)) != number(cs_scale_match.group(1)):
    errors.append("Landmark cutout scale multiplier differs.")

# Biome tint recipes use the same operation order, blend mode, colour and alpha.
mode_ids = {"color": 0, "saturation": 1, "screen": 2, "multiply": 3, "hue": 4}
js_tint_block = re.search(r"const WP_TINT=\{(.*?)\};", browser, re.S)
cs_tint_block = unity.split("static readonly Dictionary<string,TintOp[]> TintRecipes", 1)[1].split("bool ResolveAsset", 1)[0]
js_recipes = {}
if js_tint_block:
    for m in re.finditer(r"^\s*(\w+):\s*(\[.*\]),?\s*$", js_tint_block.group(1), re.M):
        ops = re.findall(r"\['([^']+)','(#[0-9a-fA-F]{6})',([0-9.]+)\]", m.group(2))
        js_recipes[m.group(1)] = [(mode_ids.get(mode, -1), colour.lower(), number(alpha)) for mode, colour, alpha in ops]
cs_recipes = {}
for m in re.finditer(r'\{"([^"]+)",new\[\]\{(.*?)\}\}', cs_tint_block, re.S):
    ops = re.findall(r'new TintOp\((\d+),"([#0-9a-fA-F]+)",([0-9.]+)f?\)', m.group(2))
    cs_recipes[m.group(1)] = [(int(mode), colour.lower(), number(alpha)) for mode, colour, alpha in ops]
if js_recipes != cs_recipes:
    errors.append(f"Biome tint recipes differ (browser {sorted(js_recipes)}, Unity {sorted(cs_recipes)}).")

# Landmark cutouts must be the same assets as those scaled/used by the Unity port.
js_cutout_block = browser.split("const WP_CUTOUTS=[", 1)[1].split("];", 1)[0]
js_cutouts = set(re.findall(r"\['([^']+)'", js_cutout_block))
cs_cutout_block = unity.split("static readonly HashSet<string> Cutouts=new HashSet<string>{", 1)[1].split("};", 1)[0]
cs_cutouts = set(re.findall(r'"([^"]+)"', cs_cutout_block))
if js_cutouts != cs_cutouts:
    errors.append("Landmark cutout asset lists differ.")

# The data can match while a changed placement step still drifts from the browser.
# Guard the shared RNG, seed composition, site order, blocking and footprint tests.
algorithm_checks = {
    "browser and Unity use the same Mulberry32 random stream":
        "a=a+0x6D2B79F5|0" in browser_index
        and "state+=0x6D2B79F5u;" in unity
        and "Math.imul(a^a>>>15,1|a)" in browser_index
        and "t=t+Math.imul(t^t>>>7,61|t)^t;" in browser_index
        and "t=(t^(t>>15))*(1u|t);" in unity
        and "t=(t+((t^(t>>7))*(61u|t)))^t;" in unity,
    "browser and Unity derive the world scatter seed from PG and WP seeds":
        "rng(Math.imul(PG.seed+5,2654435761)^Math.imul(WP.seed,40503))" in browser
        and "BiomeWorld.Seed+5" in unity and "*40503u" in unity,
    "browser and Unity create four-tile sites in the same map traversal":
        "gz<Origin+MapSize-1;gz+=SiteCell" in unity
        and "gx<Origin+MapSize-1;gx+=SiteCell" in unity
        and "const CELL=4,sites=[],used={}" in browser
        and "gz<Origin+MapSize-1;gz+=SiteCell" in unity,
    "browser and Unity shuffle candidate sites before placement":
        "sites[i]=sites[j];sites[j]=t" in browser
        and "Site tmp=sites[i];sites[i]=sites[j];sites[j]=tmp" in unity,
    "browser and Unity keep the same density threshold and thicket noise":
        "rA>dens*(.15+1.7*sstep(.35,.7,cl))" in browser
        and "site.a>density*(.15+1.7*Noise.SStep(.35,.7,cl))" in unity
        and "site.x*.055+3" in unity and "site.x*.16" in unity,
    "browser and Unity exclude player, grove, dirt, path and ice from prop sites":
        "pathField(x,z)>.12||dirtAt(x,z)>.25||biomeW(x,z,B_ICE)>.12" in browser
        and "return path>.12||soil>.25||BiomeWorld.BiomeW(x,z,BiomeWorld.Ice)>.12;" in unity,
    "browser and Unity enlarge landmark footprints before spacing tests":
        "r[4]*=1.3" in browser
        and "chosen.radius*(Cutouts.Contains(chosen.id)?1.3:1)" in unity,
    "browser and Unity keep the same distance-weighted overlap test":
        "Math.hypot(p.x-x,(p.z-z)*1.3)<(p.r||1)+ch[4]+.9" in browser
        and "Math.Sqrt(dx*dx+dz*dz)<(p.radius>0?p.radius:1)+chosenRadius+.9" in unity,
    "browser and Unity explicitly keep the seeded biome scatter fixed":
        "fixed:true,nb:fw<.5" in browser_world
        and "dragPolicy.fixedWorldProp = true;" in unity,
}
for name, ok in algorithm_checks.items():
    if not ok:
        errors.append(name)

print(f"Checked {len(js_choices)} biome choices, {len(js_items)} hand-authored POI props, "
      f"{len(js_caps)} sprite caps, {len(js_recipes)} tint recipes and {len(js_cutouts)} landmark cutouts; "
      f"{len(algorithm_checks)} scatter-algorithm conditions.")
if errors:
    for error in errors:
        print("FAIL: " + error)
    raise SystemExit(1)
print("PASS: browser world-prop catalogue and Unity scatter data match exactly.")
