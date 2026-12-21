#!/usr/bin/env python3
"""Verify browser fixed-prop drag locking survives the Unity scene/prop pipeline."""
from __future__ import annotations

import json
import re
from collections import Counter
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]


def read(path: str) -> str:
    return (ROOT / path).read_text(encoding="utf-8")


def rows(pattern: str, source: str):
    return [
        (m.group(1), float(m.group(2).rstrip("fF")), float(m.group(3).rstrip("fF")))
        for m in re.finditer(pattern, source)
    ]


browser = read("WebPreview/index.html")
browser_props = read("WebPreview/assets/props/props.js")
browser_world = read("WebPreview/assets/world/props_world.js")
builder = read("Assets/Editor/MapSceneBuilder.cs")
rig = read("Assets/Scripts/Map/MapCameraRig.cs")
scatter = read("Assets/Scripts/Map/WorldPropScatter.cs")
controller = read("Assets/Scripts/Gameplay/GameController.cs")
policy = read("Assets/Scripts/Map/BrowserPropDragPolicy.cs")
bake = json.loads((ROOT / "Assets/MapBake/WorldProps.json").read_text(encoding="utf-8"))
errors: list[str] = []

# The browser's authored showcase objects are appended without fixed=true.
show_start = browser.index("const SHOWLIST=[")
show_end = browser.index("const MUSH_SIZE=", show_start)
show_block = browser[show_start:show_end]
js_show = rows(r"\['([^']+)',\s*([-0-9.]+),\s*([-0-9.]+),", show_block)
cs_start = builder.index("static readonly BrowserShowcaseProp[] BrowserShowcaseProps")
cs_end = builder.index("static bool IsBrowserShowcaseProp", cs_start)
cs_show = rows(r'new BrowserShowcaseProp\("([^"]+)",\s*([-0-9.f]+),\s*([-0-9.f]+)\)',
               builder[cs_start:cs_end])
if Counter(js_show) != Counter(cs_show):
    errors.append(f"Unity showcase prop anchors differ from WebPreview (browser {len(js_show)}, Unity {len(cs_show)}).")

# WebPreview.showProps() emits a showcase prop only when its source type exists in PT.
registered = set(re.findall(r"id:'([^']+)'", browser_props))
registered.update(re.findall(r"\['([^']+)'", browser_world.split("const WP_CUTOUTS=[", 1)[1].split("];", 1)[0]))
registered.update(re.findall(r"\['([^']+)'", browser_world.split("const WP_TREES=[", 1)[1].split("];", 1)[0]))
show_types = {item[0] for item in js_show}
unsupported = show_types - registered
if unsupported != {"stepstone_4"}:
    errors.append(f"Unexpected showcase source availability changed: unsupported IDs are {sorted(unsupported)}.")

# Each supported showcase anchor should be represented once in the baked Unity map.
show = bake.get("show") or {}
placements = bake.get("props") or []
missing = []
duplicates = []
for prop_id, dx, dz in js_show:
    if prop_id not in registered:
        continue
    x, z = show.get("x", 0) + dx, show.get("z", 0) + dz
    matches = [p for p in placements if p.get("t") == prop_id
               and abs(float(p.get("x", 0)) - x) <= .001
               and abs(float(p.get("z", 0)) - z) <= .001]
    if not matches:
        missing.append((prop_id, x, z))
    elif len(matches) > 1:
        duplicates.append((prop_id, x, z, len(matches)))
if missing or duplicates:
    errors.append(f"Baked showcase anchors missing={missing}; duplicates={duplicates}.")

checks = {
    "browser only locks objects carrying fixed=true":
        "if(r.p.fixed&&WP.locked)continue;" in browser,
    "browser world scatter assigns fixed=true":
        "const p={t:id,x,z,k,r,fixed:true,nb:fw<.5};" in browser_world,
    "browser showcase items are appended without a fixed flag":
        "function showProps(){for(const[t,dx,dz,k]of SHOWLIST)if(PT[t])props.push({t,x:SHOW.x+dx,z:SHOW.z+dz,k:k||0});}" in browser,
    "Unity drag policy defaults to fixed for generated world props":
        "public bool fixedWorldProp = true;" in policy,
    "new baked scene tags fixed world props and leaves showcase props draggable":
        "dragPolicy.fixedWorldProp = !IsBrowserShowcaseProp(data.show, p);" in builder,
    "legacy scene migration repairs missing drag policy without overwriting existing flags":
        "spriteRenderer.GetComponent<BrowserPropDragPolicy>() == null" in builder
        and "dragPolicy.fixedWorldProp = !IsBrowserShowcaseProp" in builder,
    "regenerated biome props are explicitly fixed":
        "dragPolicy.fixedWorldProp = true;" in scatter,
    "baked showcase props and their shadows are classified separately":
        "bakedShowcaseProps.Add(child.gameObject);" in scatter
        and "bakedShowcaseShadows.Add(shadow.gameObject);" in scatter,
    "scatter regeneration preserves showcase props and the shadow-elevation links":
        "bakedShowcaseProps.Contains(bakedProps[i])" in scatter
        and "bakedShowcaseShadows.Contains(bakedShadows[i])" in scatter
        and "shadowByProp[showcaseShadowPairs[i].Key] = showcaseShadowPairs[i].Value;" in scatter,
    "user-imported props are explicitly non-fixed":
        "dragPolicy.fixedWorldProp = false;" in controller,
    "Unity locked mode skips fixed props but continues to test lower visible props":
        "if (propsLocked && policy != null && policy.fixedWorldProp) continue;" in rig
        and "if (overUi || propsLocked || propsRoot" not in rig,
}
for name, ok in checks.items():
    if not ok:
        errors.append(name)

print(f"Checked {len(js_show)} browser showcase anchors, {len(registered)} registered browser prop types "
      f"and {len(checks)} lock-semantics conditions.")
if errors:
    for error in errors:
        print("FAIL: " + error)
    raise SystemExit(1)
print("PASS: fixed-world, showcase and user-added prop dragging match WebPreview.")
