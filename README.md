# TiltedKnight — browser game ported to Unity

The original browser implementation in `WebPreview/` is the source of truth. This repository contains the Unity port plus the original runnable HTML/JavaScript game and its source assets. The port is substantially implemented, but it is **not yet verified as a complete Unity build**: the automated parity jobs cover logic and projection maths, while final rendering, Play-mode and standalone-player checks still require Unity.

## Open the Unity project

1. From the repository root, run `git lfs pull` so `TiltedKnight_Unity_Map.zip` is the real archive, not its small Git LFS pointer.
2. In Unity Hub, choose **Add → Add project from disk** and select this repository root (the folder containing `Assets/`, `Packages/` and `ProjectSettings/`).
3. Use Unity **2022.3.62f1** as specified by `ProjectSettings/ProjectVersion.txt`.
4. Open `Assets/Scenes/TK_Map.unity` and press Play. The scene is built automatically on first import. If the scene or images are missing, use **Tilted Knight → Extract map images from zip**, then **Tilted Knight → Build MAP scene (rebuild)**.

Do not press Play in an empty `Untitled` scene. `SnowDemo` is an optional isolated test, not the game scene.

## Main controls

| Input | Action |
|---|---|
| WASD / arrow keys | Move the player |
| Drag empty floor | Pan the camera |
| Mouse wheel | Zoom |
| T | Toggle tilted / top-down camera |
| 1–5 | Jump to Forest / Ice / Desert / Mushroom / Cave |
| 0 | Return to spawn |
| G | Jump to berry grove |
| C / Home | Recenter camera |
| Tab | Show or hide the menu |
| H | Show or hide the HUD |
| P | Show or hide the player marker |
| R | Change new-wall direction |
| O | Cycle wall outlines |
| Delete / Backspace | Delete selected wall |

The menu contains Mine, Walls, Hit and Turret tools; crumble settings; turret and mob controls; wall types, dimensions, colour, room presets and inspection; painted-ground settings; camera controls; world-prop controls; and layout JSON copy/import.

## What's included

- The 640 × 640 world and the original baked ground/prop artwork, extracted from the LFS map archive. The map preflight verifies full 640 × 640 base-ground coverage, every referenced prop image, all 20 browser cutouts, the stone atlas and slime sheet before rebuilding the scene.
- Player movement, collision and marker; camera pan/zoom and biome jumps/minimap.
- Mine/fill, stone depth data, wall construction and editing, room presets, wall hit/crumble physics, debris and repair.
- Turret placement, targeting, firing, bullets and damage; slime state/animation/spawning and turret interactions.
- Independent floor and wall camera angles (floor 20°–90°, wall 10°–90°), linked-angle toggle, FOV/distance controls and projected hit-testing for genuine 3D geometry.
- Original world-prop cutouts, deterministic browser-style scatter, tint recipes, contact shadows, show/hide, scale, lock and alpha-aware drag picking that ignores transparent PNG pixels.
- Painted-ground colour/seed controls, browser-equivalent ground colour maths, full-map colour updates, terrain dip and snow height.
- Floor-camera sprite billboards for world props and slimes, matching the browser's screen-facing drawing.

The Unity menu uses IMGUI, so it is functional but not styled like the browser's responsive HTML menu. The old stone-floor settings include both the original stone atlas and the browser's black-and-white outline mode.

## Adding your own prop images

In the Unity Editor, use **Add image…** or drag multiple image files onto the Game view. Each selected image is placed as five instances on safe open ground and can be removed separately.

A standalone **Windows** player uses the native file picker and supports multi-select. On other standalone targets, copy supported PNG/JPG/BMP/TGA files into:

`Application.persistentDataPath/TiltedKnight/UserProps`

Then use **Add image…** in the game menu to load them.

## Ground editor limitations

The original baked ground includes its hand-painted decoration layers. The Unity port currently supports the colour/look/seed/clearing/dip/snow controls, but the original browser controls for independently changing **speckles and dots**, **brush strokes**, and **bush group A/B** are not yet independently editable. Those controls require separating the original decoration layers from the bake; drawing another set of marks over the existing detailed art would create duplicates, so the port does not do that.

The stone-floor renderer now contains both browser modes: the original atlas/tint treatment and the black-and-white face outlines with projected one-screen-pixel strokes and ore flecks. These paths have source-level and CI regression checks, but they still need a rendered comparison in Unity 2022.3.62f1. Alpha-aware sprite picking is implemented and also needs an in-Unity interaction test.

## Automated parity checks

GitHub Actions compares browser output and the C# port for:

- Biome weights and deterministic noise.
- Digging, walls and player movement.
- Crumble physics.
- Mob and turret simulation.
- Forest/world ground colours.
- Browser `P(x,y,z)` camera projection maths.
- Floor-camera billboard semantics, alpha-aware prop-hit wiring and readable PNG import settings.
- Exact browser-to-Unity world-prop tables, biome POI entries, population caps, tint recipes and cutout lists.
- Both browser stone-floor appearance choices and their projected outline behaviour.
- Standalone Windows image-picker compilation.

To run the checks locally, use Node.js, Python 3, Playwright Chromium and Mono (`mcs`/`mono`). From the repository root:

```bash
bash Tools/parity/run_parity.sh
bash Tools/parity/run_gameplay_parity.sh
bash Tools/parity/run_crumble_parity.sh
bash Tools/parity/run_mobs_parity.sh
bash Tools/parity/run_ground_parity.sh
bash Tools/parity/run_projection_parity.sh
python3 Tools/parity/verify_prop_projection.py
python3 Tools/parity/verify_prop_asset_sources.py
python3 Tools/parity/verify_world_prop_table_parity.py
python3 Tools/parity/verify_prop_lock_semantics.py
python3 Tools/parity/verify_playerless_ground_state.py
python3 Tools/parity/verify_map_scene_preflight.py
bash Tools/parity/run_stonefloor_tracking_parity.sh
python3 Tools/parity/verify_stonefloor_style.py
```

These tests do **not** compile the whole Unity project, render the Unity shaders, test Play mode or produce a standalone build. Those checks must still be done in Unity 2022.3.62f1.
