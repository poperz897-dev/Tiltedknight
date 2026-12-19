# V13 – real grass blades (cut out, not drawn)

* `docs/tools/v13/extract_blades.py` cuts the blade marks out of `references/gemini_grass_patch_sheet.webp` (23 marks: 12 light flicks, 11 dark outlined sprigs)
  and the single blade clumps beside the berry bushes in `references/gemini_berry_bush_sheet.jpg` (6 clumps) -> `assets/ground_blades/blades.js`.
* Colour pairing: each sprite is stored as alpha + per-pixel RATIO to the green it was cut from. In game: tone = ground colour x ratio.
  Dark ground -> flicks get a stronger lightening (yellow-green); bright ground -> darker outlined sprigs appear; clumps are toned from the ground colour.
* `dBlades` (index.html) stamps them on a jittered world grid over green ground only (not soil, not sand paths), denser in noise-driven patches,
  clumps favoured along soil/path edges. Replaces the drawn `dGrass` and `dTufts` layers (functions kept, no longer in `PG_LAYERS`).
* Tuning: `BLD_CFG` (scale and grid cell), the density/tone lines in `dBlades`.
