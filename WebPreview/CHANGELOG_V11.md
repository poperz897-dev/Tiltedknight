# TiltedKnight V11 (built on the V10 zip: berry bushes, stepping stones, one raspberry monster, hand grass all kept)

## Paths (index.html: "V11: PATH FIELD ..." block, search `pathField`)
* **One path field** (`pathField`) = Gemini's paths inside the reference frame (baked mask + tan-not-soil read from the plate colour) and `pathProc` everywhere else. Sand colour, sand overlay, dip, tufts, and every "keep shrubs off the dirt" check read it, so they always agree.
* **No abrupt ends.** Four `ARMS` carry the Gemini paths out of the frame (top-left, right, bottom-left, bottom-right) and taper off, dissolving into separate dirt patches. Elsewhere `pathProc` gives winding paths over the whole 64x64 map whose width melts away smoothly (no blunt rounded ends).
* **Border.** No outline stroke any more. The edge is ragged (3 noise scales), with grass mounds biting into the dirt (`pathBite`), a dry-olive halo where it thins into grass, a faint contact shade at the lip, and a soft warm dip along the inner banks (strongest on the far/top bank).
* **Dirt.** Mottled: warped light and dark patches plus fine grain (`sandTone`), mixed with the plate colour in the grove so Gemini's own shading survives.
* **Tufts** (`dTufts`): upright blade fans on small moss mounds, painted only along real dirt edges, spaced out. They use the V10 shade rule (darker in shadowed meadow).
* **Nothing shrubby on dirt:** `dBushes`, `dFlowers`, grass sprigs and random preview props (`placeType`) now reject path colour.
* **Removed:** the tiny 2-3 blade "crow's foot" flicks of `dStrokesRef` (soil dashes stay).
* Mesh dip: `bareMask` now only uses the clearing, so the old mesh no longer lifts paths above the meadow. `LEGACY_PATH_EDGE=false`.

## Tuning
`pathProc`: `wid`, `gate` (density/width), `ARMS` list. `paintPathLayer`: `dk` (dip strength), halo `al`. `dTufts`: `k1>.92` (amount), spacing `<26/<16`.
## Not verified
Headless Chromium only (no JS errors); no live play session.
