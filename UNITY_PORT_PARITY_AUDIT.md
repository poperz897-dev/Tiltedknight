# Unity port parity audit

Reference: `WebPreview/index.html` and its loaded scripts. The browser implementation is the source of truth.

This is a working audit, not a claim that the port is complete. “Implemented” means a Unity-side implementation exists; it does not mean full Unity runtime parity has been verified.

## Implemented in Unity (runtime verification still required)

- 640x640 map data and baked world-prop/ground pipeline. Runtime initialization accounts for Unity's AddComponent/Awake order: map camera snapshots are taken after the baked prop root is assigned, and the live-ground component waits for its bake TextAssets.
- Scene-build preflight verifies the complete 640x640 low-tier ground coverage, all high-tier tiles, all 73 fixed prop types, all 4,544 baked placements, all 20 browser cutouts, both original gameplay texture sheets and the custom `ProjectColor` shader before replacing `TK_Map`. The scene serializes the stone atlas, slime sheet and runtime colour shader so standalone players do not rely on Editor-only asset lookups.
- Player movement, collision, marker, camera pan/zoom and biome jump points.
- Browser-style 150x150 biome minimap, biome/player indicator and click/drag-to-jump navigation; minimap interaction is excluded from gameplay picking and camera panning. The 1–5 biome shortcuts use the browser's sampled interior-point search.
- Ground-aware picking and prop dragging.
- Mine/fill controls and old stone depth data.
- Wall placement, selection, deletion, resizing, recolouring, pillars, duplication, rotation and room presets.
- Layout JSON export and validated JSON import. Camera JSON stores floor angle, wall angle and linked state independently; unlinked angles are no longer rejected. Imported walls replace the previous layout and clear old wall debris. Unity-generated JSON also preserves the wall axis/orientation flag; browser JSON without that extension retains the previous dimension-based fallback.
- Wall hit/crumble physics, debris and repair controls. Mixed-angle hit-testing is screen-projected instead of relying on the floor-camera ray; the crumble impulse camera position follows the browser's wall camera.
- Turret placement, targeting, firing, bullets and damage. Turret geometry, face visibility, selection bounds and raised geometry use the wall camera; turret ground anchors follow the local snow/dip elevation.
- Slime state machine, animations, spawning, sleeper rule and turret interactions. Slime sprite planes remain floor-camera billboards, while painter-depth ordering follows the browser's wall-camera eye; foot shadows follow ground elevation.
- Grass blade sprites with deterministic placement, local tint, mushroom/path/soil exclusions and forest-boundary fade.
- Stone-floor renderer first pass, including pit surfaces, exposed sides and ore overlays. Its mesh uses the independent wall projection for the exposed vertical geometry.
- Independent floor/wall camera angles (floor 20°–90°, wall 10°–90°), linked toggle, lens/FOV, distance, top-down restore and reset-to-project-values. Wall-angle limits match the browser in the menu, camera rig and JSON import. The shared pure C# projection math follows the browser's `P(x,y,z)` ground-anchor rule; 6,000 browser-generated camera cases are checked in CI.
- Baked, scattered and user-imported world-prop sprites remain floor-camera billboards anchored to their local ground height, matching the browser's `drawProp()`. The independent wall camera is reserved for genuinely 3D geometry. Drag selection intersects the actual sprite plane and samples the original PNG alpha mask using the browser's `alpha > 40` threshold; cached masks are released when temporary user images are removed. Prop textures are imported readably for this purpose, with rectangular fallback for unreadable textures.
- Browser-smoothed snow elevation (6 samples per tile, 8x8-tile cache, 1.8-tile actor smoothing) lifts the player, mobs, turrets and world props in the active map scene while painted ground is enabled; the Display menu exposes the browser's 0–0.6 tile snow-height control. Forest dip/path/vegetation bakes are initialised when the map scene starts, before gameplay queries them.
- Unity menu controls for mob spawning/removal and wall outline modes; wall outlines follow camera-facing faces and show the browser-style face subdivision grid in All mode.

## Known parity gaps

- **Painted-ground editor:** Unity exposes the four browser look presets, base/clearing/dirt colour fields, green amount and PG seed; non-reference looks use the browser's procedural colour/noise equations. A generated 1280x1280 ratio texture samples the default browser ground field at its native 2 pixels per tile, preserving finer snow-slab lips, sub-tile biome transitions and original high-frequency baked tile detail while recolouring the full 640x640 map for palette, seed, snow-height and clearing-dip/hillshade changes. The live comparison window follows the camera. Original speckles, brush strokes and bush-group switching are not yet independently editable in Unity. They are already present in the baked reference texture; drawing another live copy over that texture would create duplicates, so this needs an actual source-layer/bake solution rather than overlaying extra copies.
- **Snow V14c:** biome colour/slab math and smoothed actor/prop height field are active. Snow-height changes repaint the full baked-ground colour field through the ratio overlay, so snow tops, side faces and contact colouring respond in the real map scene; a separate snow demo is not used.
- **World-prop workflow:** Unity can show/hide, scale, lock and drag baked props. The lock now follows the browser's optional `fixed` flag: biome-wide scatter remains locked by default, while the berry-grove showcase props and user-imported images remain draggable when the lock is on. Fresh scene builds tag each baked prop from its exact browser showcase anchor; the v14 scene migration adds equivalent metadata to existing generated scenes without overwriting flags already saved there. The weighted table was checked against the browser source (63 registered prop types, 65 biome choices, 38 POI entries, 27 explicit caps plus the default cap, 18 cutouts and 12 tint recipes). “Scatter again” runs the browser's WP_TABLE/WP_POI/WP_CAP algorithm with the same seeded random stream, biome density, campsite reservation, local type penalties, spacing and spawn/clearing/path/soil/snow exclusions. The scene builder loads the full original cutout pack and biome tint variants use the original WP_TINT recipes. Baked, regenerated and user-imported sprites are floor-camera billboards anchored at the local terrain height, matching the browser's `drawProp()`; the separate wall camera affects 3D geometry, not sprite billboards. Changing PG seed regenerates only the generated biome-prop layer while preserving baked and user-imported props. Placement coordinates and random values retain double precision to match the browser's seeded layout. Each click advances WP seed, preserving baked props and user-added images while replacing only generated scatter. Custom image props can be added in Play mode (five browser-sized instances are placed in visible open ground) and removed without touching baked props. Generated mushroom-group and berry-bush props receive browser-style soft contact shadows from the existing project shadow texture. The Unity Editor supports its native picker and Game-view multi-file drag-and-drop; standalone Windows builds have a native multi-select image picker, while other standalone targets load images copied into `Application.persistentDataPath/TiltedKnight/UserProps`. Imports reject encoded files above 64 MB and decoded images above 32 megapixels or 8192 pixels on either side. The Windows picker has been compile-checked but still needs to be exercised in an actual Windows player.
- **Old stone floor:** Unity's renderer uses the original 8x8 atlas, deterministic tile variants, depth tinting, exposed pit rims/walls and ore overlays. The browser's black-and-white style selector is also wired: black floor faces, white cell/wall borders and white ore flecks. The outline is a projected mesh approximation of the browser's one-screen-pixel canvas stroke; exact perspective, edge width, and full parity still require screenshot comparison in Unity.
- **Menu presentation:** Unity uses an IMGUI menu; it is functional but not styled like the browser's responsive HTML menu.
- **Persistence:** the browser source has no localStorage save system. Unity supports copying a layout as JSON and importing a pasted layout; separate disk save slots are not part of the browser source and have not been invented.
- **Visual/runtime verification:** alpha-mask picking, the standalone Windows file picker and floor/wall separation have source-level/static checks, but still need in-Unity Play-mode tests and screenshot comparisons on the target machine.

## Automated parity coverage

The GitHub Actions workflow compares original browser output with the C# port for biome/noise samples, digging/walls/player movement, crumble physics, mob/turret simulation and ground colours. The camera step compares 6,000 actual browser `P()` results with the same pure C# math used by `MapCameraRig`. These checks do not compile or run the entire Unity project, render shaders, or replace Play-mode/screenshot testing.

## Required verification

- Open the project in Unity 2022.3.62f1 and confirm there are no compile errors.
- Test each tool and setting in Play mode against the same browser map/seed.
- Compare screenshots at matching camera angles, zoom and map coordinates.
- Test large-map performance and memory use.
- Build and run a standalone player.

## Suggested completion order

1. Fix any discrepancies found by the now-independent biome, gameplay, crumble, mob/turret, ground and camera-projection CI jobs.
2. Open Unity 2022.3.62f1 and compare independent-angle rendering, alpha-aware sprite picking, stone floor, snow slab, wall outlines and object ordering against the browser at matching coordinates.
3. Design a genuine separate base-ground/decor bake so speckles, brush strokes and bush-group variations can be edited without drawing duplicate copies over the existing detailed bake.
4. Compare the remaining menu controls and user-image placement behaviour against the browser, including the native Windows picker in a real standalone player.
5. Run Unity Play-mode, performance and standalone-build verification.
