# Unity port parity audit

Reference: `WebPreview/index.html` and its loaded scripts. The browser implementation is the source of truth.

This is a working audit, not a claim that the port is complete. “Implemented” means a Unity-side implementation exists; it does not mean runtime parity has been verified.

## Implemented in Unity (runtime verification still required)

- 640x640 map data and baked world-prop/ground pipeline. Runtime initialization now accounts for Unity's AddComponent/Awake order: map camera snapshots are taken after the baked prop root is assigned, and the live-ground component waits for its bake TextAssets instead of permanently failing during Awake.
- Player movement, collision, marker, camera pan/zoom and biome jump points.
- Browser-style 150x150 biome minimap, biome/player indicator and click/drag-to-jump navigation; minimap interaction is excluded from gameplay picking and camera panning. The 1–5 biome shortcuts use the browser's sampled interior-point search.
- Ground-aware picking and prop dragging.
- Mine/fill controls and old stone depth data.
- Wall placement, selection, deletion, resizing, recolouring, pillars, duplication, rotation and room presets.
- Layout JSON export and validated JSON import, including camera settings for linked-angle layouts; imported walls replace the previous layout and clear old wall debris. Unity-generated JSON now also preserves the wall axis/orientation flag; browser JSON without that extension retains the previous dimension-based fallback.
- Wall hit/crumble physics, debris and repair controls.
- Turret placement, targeting, firing, bullets and damage.
- Slime state machine, animations, spawning, sleeper rule and turret interactions.
- Grass blade sprites with deterministic placement, local tint, mushroom/path/soil exclusions and forest-boundary fade.
- Stone-floor renderer first pass, including pit surfaces, exposed sides and ore overlays.
- Browser-smoothed snow elevation (6 samples per tile, 8x8-tile cache, 1.8-tile actor smoothing) now lifts the player, mobs, turrets and world props in the active map scene while painted ground is enabled; the Display menu exposes the browser's 0–0.6 tile snow-height control. Forest dip/path/vegetation bakes are initialised when the map scene starts, before gameplay queries them.
- Unity menu controls for mob spawning/removal and wall outline modes; wall outlines now follow camera-facing faces and show the browser-style face subdivision grid in All mode.

## Known parity gaps

- **Camera controls:** Unity exposes a shared floor/wall pitch (20°–90°), lens/FOV (4°–50°), distance (16–150 tiles) and reset-to-project-values controls. The browser's unlinked floor/wall mode still needs a separate wall projection and matching hit-testing; Unity deliberately keeps both angles linked until render and input paths can be ported together.
- **Painted-ground editor:** Unity exposes the four browser look presets, base/clearing/dirt colour fields, green amount and PG seed; non-reference looks use the browser's procedural colour/noise equations. A generated 1280x1280 ratio texture now samples the default browser ground field at its native 2 pixels per tile (rather than averaging down to 1 sample per tile), preserving finer snow-slab lips, sub-tile biome transitions and the original high-frequency baked tile detail while recolouring the full 640x640 map for palette, seed, snow-height and clearing-dip/hillshade changes. The live comparison window still follows the camera, and the clearing dip updates the detailed and flat ground meshes. Original speckles, brush strokes and bush-group switching remain to be ported as separately editable decor layers.
- **Snow V14c:** the biome colour/slab math and smoothed actor/prop height field are active. Snow-height changes now repaint the full baked-ground colour field through the ratio overlay, so snow tops, side faces and contact colouring respond in the real map scene; a separate snow demo is not used.
- **World-prop workflow:** Unity can show/hide, scale, lock and drag baked props; the weighted table was checked against the browser source (63 choices, 38 POI entries, 27 explicit caps plus the default cap, 18 cutouts and 12 tint recipes). "Scatter again" runs the browser's WP_TABLE/WP_POI/WP_CAP algorithm with the same seeded random stream, biome density, campsite reservation, local type penalties, spacing and spawn/clearing/path/soil/snow exclusions. The scene builder now loads the full original cutout pack rather than relying only on props present in the baked seed, and missing browser tint variants are reproduced by a shared sprite shader using the original WP_TINT recipes. Changing PG seed also regenerates only the generated biome-prop layer while preserving baked and user-imported props. Placement coordinates and random values retain double precision to match the browser's seeded layout. Each click advances WP seed, preserving baked props and user-added images while replacing only generated scatter. Custom image props can be added in Play mode from the Unity Editor (five browser-sized instances are placed in visible open ground) and removed without touching baked props. Generated mushroom-group and berry-bush props also receive the browser-style soft contact shadows from the existing project shadow texture. The native file picker and Game-view multi-file drag-and-drop importer are Editor-only; standalone runtime file picking remains unported.
- **Old stone floor:** Unity's current stone renderer uses the original 8x8 atlas, deterministic tile variants, depth tinting, exposed pit rims/walls and ore overlays; exact perspective and complete parity still require visual comparison. The optional black-and-white browser design mode is intentionally out of scope.
- **Wall outlines:** Off/At hit/All modes exist. Intact walls outline only camera-facing faces; All mode adds the browser's face subdivision grid. Damaged walls now outline exposed camera-facing faces of every live voxel in All mode, while At hit limits outlines to hot voxels. Neighbour masks suppress internal faces as in browser `drawVox()`.
- **Menu presentation:** Unity uses an IMGUI menu; it is functional but not styled like the browser's responsive HTML menu.
- **Snow repaint:** changing snow height updates actor/prop elevation and the full-map ratio overlay; the 64x64 live colour window is a separate comparison view. Clearing-dip changes refresh both detailed and flat ground geometry. The original high-frequency baked ground detail remains underneath the colour ratio.
- **Persistence:** Unity now supports copying a layout as JSON and importing a pasted layout. Unlinked floor/wall camera-angle imports are rejected because independent wall-angle rendering is not implemented; disk-based save slots are also not implemented.

## Required verification

- Open the project in Unity 2022.3.62f1 and confirm there are no compile errors.
- Test each tool and setting in Play mode against the same browser map/seed.
- Compare screenshots at matching camera angles, zoom and map coordinates.
- Test large-map performance and memory use.
- Build and run a standalone player.

## Suggested completion order

1. Close the visual gaps: stone floor, snow slab, ground height and biome transitions.
2. Port the remaining browser controls/workflows: independent wall angle and separately editable painted-ground decoration layers.
3. Compare every gameplay interaction and repair mismatches.
4. Match menu behaviour and export/import.
5. Run Unity Play-mode and standalone verification.
