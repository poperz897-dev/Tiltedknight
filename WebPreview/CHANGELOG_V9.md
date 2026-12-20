# TiltedKnight V9 change log
IMPORTANT: the ZIP supplied was the V7 project (README/code are V7; no V8 build, no "?v7" flag). V9 is built on that V7 project, so V7 ground colouring is simply untouched. The V8 build and the four grassblade close-ups were not in the upload.

## Done
1. Ground colouring: V7 colour system unchanged. V8's lower dark-green-oval density re-applied to leaf flecks (dLitterRef keep-probability .22 -> .12 on grass, 1 -> .55 on soil). V8's blur/washout not reintroduced. (V8's exact settings were not available: this is my reading of the screenshot.)
2. Shrubs: new artwork assets/ground_v9/shrub_*.png derived from the 16 existing special_bush sprites: black outline dissolved into local leaf colour, muted olive palette, soft noisy edge. Drop-shadow ellipse removed. Originals in assets/props untouched. Script: docs/tools/v9/make_ground_details_v9.py
3. Pathway depth - see below.
4. Mushrooms: MUSH_ZONES built from SHOWLIST; bushes, flowers, pebbles, leaf flecks and grassblades are not painted inside them. Pigment dots/strokes may still run underneath.
5. Grassblades: NOT assets. Painted straight into the floor bake (dGrass): 2-5 thin curved strokes, no outline, colour taken from the ground under them (light ground -> darker blades, dark ground -> lighter blades). Placed on soil/meadow and sand/meadow borders, rare in open meadow, one group per jittered grid cell.

## Pathway depth (what was reused)
Existing: depths[] (integer block levels), drawCell y=-depth fed through P(), blocked() reads depths[]. Integer levels are whole blocks and anything >0 is impassable, and the painted floor ignores them, so they cannot make a subtle slope.
Reused: the same P() projection and the same cell-vertex mesh. Added a fractional height (tiles) per vertex, from the distance to the soil clearing / sand path; the clearing stays at 0 and the ground eases down ~2.8 tiles outward by "Edge drop" (default 0.25, menu: Display > Floor, adjustable and switchable). Objects use EL so they stand on the lowered ground. depths[], collision, mining untouched; walls flatten the height under them like they flatten depths. The old painted path-edge shade (LEGACY_PATH_EDGE) is switched off; only a faint hill-shade from the height field remains.
Honest limit: with a flat painted texture the effect is subtle (see shots/dip_compare.png, top off, bottom 0.4).

## Validation
Ran in headless Chromium: no JS errors, movement works (headless runs ~16 fps vs 19 for V7). shots/comparison_gemini_v7_v9.png. Not verified: a live play session by a human.

## Update 2
- Berry bushes: the small berry bush (top-left of gemini_berry_bush_sheet.jpg) was cut out (assets/props/berry_bush_small.png + _mirror.png) and placed where the Gemini reference has its berry bushes: the mirrored one bottom-right, unmirrored ones top-right and left edge (SHOWLIST, positions measured from the reference through the game's own screen->ground projection).
- Removed the dark-green oval leaf flecks (dLitter layer no longer runs).
- Grassblades: no more procedural scatter. 32 marks are placed by hand around the soil border (HAND_GRASS list in index.html: angle, offset, blade count, scale). Each mark is 3-5 leaf-shaped tapered blades, painted into the floor bake, colour from the ground (darker on light ground, lighter on dark), soft halo, one darker edge line per blade, one darker blade per mark, no outline, every 4th mark barely visible.

## Update 3
- Top-right berry bush corrected: it is the Double Bush Cluster (mirrored), cut out as assets/props/berry_bush_double(.png/_mirror.png). Placed to run off the screen edge like Gemini. Left bush also placed partly off-screen. Bottom-right unchanged.
- Shadow-zone rule (drawProp -> shadedSprite): lightest meadow green = base; each darker green darkens props standing in it (up to 55% toward a deep teal). Shade is sampled over the whole picture, so a prop on two shades is lighter on one part and darker on the other. Soil/sand are ignored. Applies to all props incl. mushrooms; cached per prop position.
- Berry bushes get a soft contact shadow.
- Grassblades: tone-on-tone with the ground (light ground -> slightly darker, dark ground -> slightly lighter), soft blur, no edge lines; one slightly darker blade per mark.

## Update 4
- Shadow rule is now two-way: base light green = 70th percentile of the meadow; darker greens darken props (up to 55% deep teal), lighter patches (up to the 97th percentile) lightly warm/brighten them (up to 28%). A prop on two shades is partly lighter, partly darker.
- Preview image is now Gemini vs V9 only (comparison_gemini_v9.png); the V7 panel was dropped.

## Update 5
- Shade on props now uses a MULTIPLY blend (shadedSprite) instead of a dark-teal alpha overlay: berries keep their red and just get darker, foliage darkens properly. Berry bushes also get a darker underside (like the Gemini art). Light patches still give a warm lift (max 20%).
- Measured shade under the bushes: -0.7 to -0.9 (i.e. the rule WAS applied before; the overlay method just greyed the berries).

## Update 6
- Shade rule no longer ignores soil: it reads the meadow-green field that lies under the whole map (meadowCol, the colour field sampled from the Gemini reference, taken before soil/sand are mixed in). Every prop, including the ones on the dirt clearing, now gets the light/shade of the area it stands in (multiply for shade, warm lift for light patches). Not applied to creatures/player (they are not props).

## Update 7
- One raspberry monster (bottom centre) instead of three, as in the Gemini reference.
- Stepping stones: cut out of references/gemini_stepping_stones_sheet.jpg (assets/props/stepstone_*.png, mirrored variants _3m/_5m) and placed at the 10 stone positions measured from the Gemini clearing. The old baked grey-oval pebbles on the soil are no longer painted.
- Shadow rule restricted to GREEN ground again: each part of a prop is weighted by how green the ground under it is, so props on the brown clearing/sand are untouched and a prop on a green/brown border is only shaded on its green part.
- Not changed: the two apples (not in Gemini, were part of the V7 set-up) - say if they should go.

## Update 8
- Stepping stones: softened heavy black outlines to dark mossy-grey edges, slightly softer alpha fringe for ground integration, mild moss-green midtone lift.
- Stone positions/scales tweaked to sit closer to the Gemini dirt-patch layout (tighter left cluster, adjusted right cluster).
- Removed the two apples from the clearing (not present in the Gemini reference).

## Update 10 – paths, grassblades, berry shadow
- **Grassblades:** denser HAND_GRASS ring + secondary grid of short sprigs near soil/path borders (sparse in open meadow). Thinner strokes, slightly higher opacity, less blur — closer to Gemini’s many short tone-on-tone blades.
- **Paths:** re-enabled mild sunken-path bank shading (LEGACY_PATH_EDGE) with softer amounts; sand mix weight raised slightly so trails read more clearly against the meadow.
- **Berry bushes:** milder underside darkening and contact shadow, and a gentler multiply in shade, so berries stay redder while still sitting in soft ground shade (Gemini has darker lower foliage, but the previous pass was overdoing the red loss).
