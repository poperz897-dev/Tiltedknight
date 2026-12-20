# Gemini reference reconstruction – ground pass

**Original project version:** TiltedKnight v5 clean (`archive/v5_original/index.html` is the untouched original `index.html`).
**Target:** `references/gemini_forest_reference.webp` (lossless copy; the unchanged upload is `references/gemini_forest_reference_original.jpg`, 1344×768).
**Scope of this delivery:** all seven stages (investigation, colour extraction, ground, validation, grassblades, one major asset = the mushroom, final integration).

## 1. How v5 renders the ground (Stage 1)
- One canvas (`cv`/`g`). `frame()` walks every map cell back to front and calls `drawCell`; with `COVER` on (painted ground, the default) that calls `paintCell(x,z)`.
- The floor is **painted in 8×8-tile chunks** (`PCH=8`, 64 px/tile → 512 px chunk canvases, 8 px margin) by `genChunk`, cached in `pgChunks`, with 3 chunk builds per frame (`pgBudget`). Far cells use smaller LOD copies (`lodOf`). Cells are mapped to the screen as affine triangles (`paintTri`) using the unchanged projection `P()`/`pr()`.
- Layer 1 of a chunk = a soft colour field from `groundCol(wx,wz)` (16 samples/tile). Layer 2 = `paintDecor`, which replays `PG_LAYERS` (`dBlotches, dStrokes, dDots, dPebbles, dLitter, dBushes, dFlowers`) for the chunk **and its 8 neighbours** with an RNG seeded from chunk index + `PG.seed`, so chunks join without seams and everything is deterministic.
- The "clearing" in v5 was `SHOW={x:6,z:-16,r:7.2}` inside `groundColOld`: a warped oval mixed with purple `[86,64,92]`. It is only visual – collision/pits/`depths` are not touched (digging is off while painted).
- Props (`SHOWLIST`, `#grove`) are separate sprites drawn by `drawScene` after the floor, depth-sorted by the existing code. Not changed.

## 2. Colour extraction (Stage 2)
Tools: `docs/tools/extract.py` (sampling) and `docs/tools/bake.py` (world-space bake). Method: reference at native 1344×768; 26 object/HUD/tree/bush rectangles excluded; 16 px cells, median colour, cells with luminance σ>22 dropped (edges, small objects, outlines); remaining cells classed soil / sand-path / grass / moss and clustered in Lab with k-means.
Outputs in `docs/colour_extraction/`: `palette_sheet.png` (visual palette), `palette.json`, `spatial_map_classes.png`, `spatial_map_cells.png`, `baked_preview.png`, `colour_comparison_ref_v5_v6.txt`.

| Family | Sampled colours |
|---|---|
| Soil (clearing) | `#5a4a38`, `#61523b` (38 %), `#6a5a41`, olive-brown `#605a3d`, rim `#6b6943` |
| Soil radial bands (centre → rim) | `#6b5b42` → `#64553e` → `#5f513a` → `#5f523b`, then `#6d824e` at the edge |
| Grass dark/shadow | `#2b463b`, `#395b42`, `#487048`, `#536344` |
| Grass mid / sunlit | `#618f55`, `#71834d`, `#7f934f`, `#76a455` |
| Yellow-green halo outside the clearing | median `#7e9150` (r 1.1–1.35) |
| Sand paths | `#ac935c`, olive-tan `#88864d`, shaded `#675f47` |
| Moss-olive ring | `#667449`, `#738548` |

**Spatial findings** (clearing = ellipse centre (640,340), a=370, b=190 px): soil is almost uniform and warm-brown with only ±5 RGB drift, slightly more olive at the rim; just outside it a lighter yellow-green halo; dark blue-green shadow areas sit at the outer corners (upper-left, left, lower-right); sand paths run to the top, upper-right, right and lower-left; grass is mostly mid/sunlit with dark patches (~15 % of cells).

## 3. What was changed (Stage 3)
File modified: **`index.html` only** (function list below). Nothing in world coordinates, camera, depth sorting, collision, terrain depths or gameplay was touched.
- New default look **"Forest reference"** (`PG.ref=true`, button `lk_ref` in Menu > Painted ground). The old Forest/Desert/Night looks still work (`PG.ref=false`) and "Old stone floor" is unchanged.
- `REFB` (≈70 KB base64): the reference's soil mask, sand mask, validity mask and grass/soil/sand colour fields **re-projected into world coordinates relative to `SHOW`** (0.25-tile masks, 0.5-tile colours; `docs/tools/dumpgrid.js` + `bake.py`). Reads are pure functions of world position (`refLook`, `refWarp`, `refSoilAt`), so the map is deterministic and identical on every revisit. Outside the baked area (or when zoomed out) the same sampled palette is used procedurally (`rampG` noise ramp, sand patches by noise), so the whole map keeps the character.
- `groundColRef` = A base terrain (sampled grass field + mottling), sand paths with brushed olive edges, **organic clearing**: warped mask threshold (edge is never a smooth oval), 4 overlapping soil shades, olive rim, thin moss band, no gameplay change.
- Layers B–D in reference mode (`dBlotchesRef`, `dStrokesRef`, `dDotsRef`) plus soil-aware `dPebblesRef` (flat grey-green stones) and `dLitterRef` (dark leaf flecks, dense on soil). Grass strokes are long and directional; soil strokes are short and irregular; mark colours come from the ground colour under each mark. Random numbers are drawn in fixed order before any visibility test so neighbouring chunks replay identical marks.
- Functions changed: `dirtAt` (returns the soil mask in reference mode), `groundCol` (dispatches), old body renamed `groundColOld`, five `d*` layer functions (early branch), `frame()` (navy vignette/warm glow overlay skipped in reference mode because it shifted the sampled colours).
- Assets created: see section 3b. Assets replaced: none (no existing sprite was overwritten). Assets archived: original `index.html` in `archive/v5_original/`.

## 4. Validation (Stage 4)
Screenshots in `docs/screenshots/` (`00_comparison_ref_v5_v6.png` = reference / clean v5 / modified, same 1344×768 `#grove` view; `04_*` = panned and zoomed views, no seams).
Mean absolute RGB difference to the reference over 19 sampled regions: **clean v5 = 20.0, modified = 6.6** (soil regions 1–7, grass 2–9, paths 5–9). Headless Chromium: no page errors, ≈32 fps.


## 3b. Grassblades and mushroom (Stages 5–6)
All new sprites are transparent PNGs in **`assets/ground_ref/`** (existing `assets/props/` untouched), generated by `docs/tools/make_ground_sprites.py` from observation of reference crops (silhouette, outline weight, olive fill with lit half, midrib). Contact sheet: `docs/screenshots/06_new_sprites_sheet.png`. The project had no grassblade assets to reuse.
- Grass (each in a sunlit and a shaded colour variant, chosen from the ground luminance under it): `grass_tall_a` (8 blades), `grass_tall_b` (5, leaning), `grass_wide` (two fans), `grass_tuft_a/b` (small 4–5 blade tufts), `grass_sprig_a/b/c` (tiny 2–4 stroke sprigs without outline, the smallest marks in the reference), `grass_fern` (serrated frond, rare).
- Mushroom (Stage 6): `mushroom_big_orange`, `mushroom_small_red`, `mushroom_small_orange` – cap/stem proportions, outline, cream spots and orange/red cap colours taken from the bottom-left cluster in the reference.
- Integration: new layer `dUpright` (appended to `PG_LAYERS`, so existing layer seeds are unchanged). Sprites are painted into the cached ground chunks, standing upright via the same inverse-tilt transform the bush sprites use, with a small soft ground shadow, so they sit on the ground and never float. Placement is a deterministic function of chunk + seed (sparse random scatter: tall/wide clumps rare and kept away from the clearing, tufts/sprigs sparse and kept off the soil, mushroom groups rare) **plus** 20 anchors measured from the reference (`UPGROVE`, via `docs/tools/anchors.js`) so the `#grove` view matches the mock-up's layout.
- Only active in the Forest reference look.

## 4b. Final integration check (Stage 7)
Served over HTTP in headless Chromium: no page errors; `genChunk` twice for the same chunk gives byte-identical canvases (deterministic); ≈37 fps at `#grove`; panned right/up/far-left and zoomed out (`docs/screenshots/04_*`): no seams, sprites sit on the ground; Menu > Display > Floor "Old stone floor" and the Desert look still work (`05_*`). All 50 files of the original package are still present and byte-identical except `index.html` (changed) and `README.txt` (one note added at the top).

## 5. Known visual differences / remaining tasks
- Not recreated: twigs, pink petals, extra clover/leaf clusters and the berry bush at the lower right (the existing v5 `special_bush_*` sprites are still scattered), plus the HUD/trees from the mock-up.
- Two dark corner shadows (upper-left, lower-right) are lighter than the reference (regions `grass_UL`, `grass_LR`, ≈16–21 RGB off).
- Brushwork is softer than the painted reference; the sand halo around the clearing is a little greener than in the reference.
- Existing sprites (berry brutes, apples, slimes etc.) in `#grove` are the v5 showcase props and differ from the mock-up's props; untouched.
- Only the `#grove` area carries the baked reference layout; elsewhere it is procedural from the same palette.
- The grass sprites are my own vector-style drawings: the silhouettes match the reference but their line quality is cleaner/less painterly than the AI image; the fern reads more like a single leaf. Sprite scale was reduced once after the first render (they were ~1.5× too big).
- Sprites are baked into the ground chunks, so a character or prop is always drawn on top of them (same as the existing bush sprites).

## 6. Testing results
`node --check` on both inline scripts: OK. Page loads with no console errors; panning to 4 other places and zooming out show no chunk seams or popping; deterministic repaint verified by revisiting the start view.
