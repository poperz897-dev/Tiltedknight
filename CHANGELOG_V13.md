# V13 – real grass blades (cut out, not drawn)

* `docs/tools/v13/extract_blades.py` cuts the blade marks out of `references/gemini_grass_patch_sheet.webp` (23 marks: 12 light flicks, 11 dark outlined sprigs)
  and the single blade clumps beside the berry bushes in `references/gemini_berry_bush_sheet.jpg` (6 clumps) -> `assets/ground_blades/blades.js`.
* Colour pairing: each sprite is stored as alpha + per-pixel RATIO to the green it was cut from. In game: tone = ground colour x ratio.
  Dark ground -> flicks get a stronger lightening (yellow-green); bright ground -> darker outlined sprigs appear; clumps are toned from the ground colour.
* `dBlades` (index.html) stamps them on a jittered world grid over green ground only (not soil, not sand paths), denser in noise-driven patches,
  clumps favoured along soil/path edges. Replaces the drawn `dGrass` and `dTufts` layers (functions kept, no longer in `PG_LAYERS`).
* Tuning: `BLD_CFG` (scale and grid cell), the density/tone lines in `dBlades`.

## v13b – tone matching + density
* Colour matched to the Gemini ground (tone-on-tone, hue follows the local green): sprigs ~8-20% darker than the green under them (teal-leaning in shade),
  light flicks only ~5-13% lighter (same hue), clumps at the ground's own value in shade and a little lighter in sun. Drawn with partial alpha.
* About 40% fewer marks and about half the clumps (`BLD_CFG.markCell/clumpCell` and the `dn` density lines in `dBlades`).

## v13c – back to even coverage, Gemini's own colours
* v13b was too thin and too flat. Coverage is even over all the green again (only a gentle density wobble), about the v13a spread with slightly fewer marks.
* Colours = the blades' own ratio to the green they were cut from (what Gemini painted), no extra tinting. Blue lift is capped so flicks stay yellow-green on dark ground.
