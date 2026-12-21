# Unity port parity audit

Reference: `WebPreview/index.html` and its loaded scripts. The browser implementation is the source of truth.

This is a working audit, not a claim that the port is complete. “Implemented” means a Unity-side implementation exists; it does not mean runtime parity has been verified.

## Implemented in Unity (runtime verification still required)

- 640x640 map data and baked world-prop/ground pipeline.
- Player movement, collision, marker, camera pan/zoom and biome jump points.
- Ground-aware picking and prop dragging.
- Mine/fill controls and old stone depth data.
- Wall placement, selection, deletion, resizing, recolouring, pillars, duplication, rotation and room presets.
- Layout JSON export and validated JSON import, including camera settings for linked-angle layouts; imported walls replace the previous layout and clear old wall debris. Unity-generated JSON now also preserves the wall axis/orientation flag; browser JSON without that extension retains the previous dimension-based fallback.
- Wall hit/crumble physics, debris and repair controls.
- Turret placement, targeting, firing, bullets and damage.
- Slime state machine, animations, spawning, sleeper rule and turret interactions.
- Grass blade sprites with deterministic placement, local tint, mushroom/path/soil exclusions and forest-boundary fade.
- Stone-floor renderer first pass, including pit surfaces, exposed sides and ore overlays.
- Unity menu controls for mob spawning/removal and wall outline modes; wall outlines now follow camera-facing faces and show the browser-style face subdivision grid in All mode.

## Known parity gaps

- **Independent floor and wall cameras:** the browser supports separate floor and wall angles, with a link toggle. Unity currently uses one camera pitch for both.
- **Painted-ground editor:** the browser exposes look presets, bush group, base/clearing/dirt colours, clearing amount, dots, brush strokes, dip enable/amount, seed and repaint/reset actions. Unity currently displays the baked ground but does not expose this full editing workflow.
- **Snow V14c:** the biome math for snow coverage, slab top/side/shadow and height already exists in `BiomeWorld`; it is not yet rendered as a live overlay on the full map, and player/prop height response is not integrated. The isolated `SnowDemo` test scene has been removed; snow must be implemented in the actual map scene.
- **World-prop workflow:** Unity can show/hide, scale, lock, drag and jump to existing props. Browser also supports re-scattering, adding image props and removing added images; those workflows are not ported.
- **Old stone floor:** Unity's current stone renderer uses the original 8x8 atlas, deterministic tile variants, depth tinting, exposed pit rims/walls and ore overlays; exact perspective and complete parity still require visual comparison. The optional black-and-white browser design mode is intentionally out of scope.
- **Wall outlines:** Off/At hit/All modes exist. Intact walls outline only camera-facing faces; All mode adds the browser's face subdivision grid. Damaged walls now outline exposed camera-facing faces of every live voxel in All mode, while At hit limits outlines to hot voxels. Neighbour masks suppress internal faces as in browser `drawVox()`.
- **Menu presentation:** Unity uses an IMGUI menu; it is functional but not styled like the browser's responsive HTML menu.
- **Persistence:** Unity now supports copying a layout as JSON and importing a pasted layout. Unlinked floor/wall camera-angle imports are rejected because independent wall-angle rendering is not implemented; disk-based save slots are also not implemented.

## Required verification

- Open the project in Unity 2022.3.62f1 and confirm there are no compile errors.
- Test each tool and setting in Play mode against the same browser map/seed.
- Compare screenshots at matching camera angles, zoom and map coordinates.
- Test large-map performance and memory use.
- Build and run a standalone player.

## Suggested completion order

1. Close the visual gaps: stone floor, snow slab, ground height and biome transitions.
2. Port the missing browser controls/workflows: independent wall angle, painted-ground settings and prop scatter/import.
3. Compare every gameplay interaction and repair mismatches.
4. Match menu behaviour and export/import.
5. Run Unity Play-mode and standalone verification.
