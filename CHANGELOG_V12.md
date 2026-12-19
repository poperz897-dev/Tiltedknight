# TiltedKnight V12: the big map and the biomes (built on V11)

The map is now **192 x 192 tiles** (3 x 3 times the old 64 x 64) with five biomes. The green forest, your dirt clearing, the berry grove and the paths are unchanged and sit on spawn.

```
              ICE (north)
  MUSHROOM  <-  FOREST  ->  DESERT
 (west, blue/purple)  (spawn)  (east)
          UNDERGROUND (south, teaser)
```

## Getting around
* Minimap bottom-left: **click or drag it to jump**. The box shows roughly what is on screen.
* Keys **1 to 5** jump to Forest, Ice, Desert, Mushroom, Underground.
* The biome name shows above the minimap.
* Menu > Display > **Lock world props**: on by default so clicks go to your tool instead of dragging a prop. Untick it to drag things around again.

## Files
| file | what it holds |
|---|---|
| `assets/world/biomes.js` | biome layout, ground colours, ground decor (drifts, cracks, crystals, dunes, cacti, glowing mushrooms ...), minimap |
| `assets/world/props_world.js` | where your sprites are placed, per biome, and the recoloured variants |
| `assets/world/cutouts/` | your cutout pack (cacti, bones, snow bushes and rocks, mushrooms, crystals): these are the landmark objects of each biome |
| `index.html` | map size, forest paint limited to the forest, draw loop only visits what is on screen |

## Tuning (all near the top of the files)
* **Layout / size of biomes**: `BIO_CEN`, `BIO_SCALE` (smaller number = bigger area), `BIO_BLEND` (border softness) in `biomes.js`.
* **How many props**: `WP.density` per biome in `props_world.js`. **What grows where**: `WP_TABLE` (weights, size `k`, footprint radius).
* **Camps** (crate, coins, potion, mushroom mobs): `WP_POI`. The mushroom hollow has two camps with the red mushroom creature as a static preview.
* **Shrubs painted on the ground** (the ones that overcrowded): now skipped 60% of the time (was 25%), only inside noisy "thickets", forest biome only. See `dBushes` in `index.html`.
* **Scatter again** re-rolls all world props. The same seed always gives the same world.

## Cutout pack
The cacti, bones, snow bush / rocks / spires, glowing mushrooms and cave crystals are your own cutouts (`assets/world/cutouts`), placed as normal depth-sorted props. They replaced the versions I had painted with code. Size: `WP_CUT_SCALE` and the `k` values in `WP_TABLE`; how many: `WP.density`. The small grass tufts, drifts, cracks, ripples and spores on the ground are still painted by code (`biomes.js`) because there is no art for them.

## Trees
Two tree sprites (`assets/world/cutouts/tree_a.png`, `tree_b.png`, cut out of your Gemini images) grow only in the forest biome, in loose groves with open meadows between. They keep off spawn, the clearing and the paths. Size: `WP_TREE_K`; how many: `WP_CAP` (tree_a / tree_b) and their weight in `WP_TABLE[0]`.

## No spam
* `WP_CAP` is a hard limit per sprite shape for the whole world (tinted copies count toward the same limit), and sites are visited in random order so every biome gets its share.
* Measured with a sliding screen-sized window: about 5 to 9 props per screen on average and never more than 16; no single sprite more than 5 or 6 in one screen. Total about 600 props on the 192 x 192 map (it was about 1050).
* Painted ground shrubs are rarer again (80% skipped, thicket noise threshold raised).

## Fewer repeats
Props are chosen per site with a penalty for every prop of the same type nearby, plus minimum spacing, so one asset cannot dominate an area. A low-frequency "thicket" noise leaves open meadows between clumps.

## Colour variants (no new art)
The sprites are recoloured when the page loads: frosted bushes and rocks, bleached desert wood, sandstone rocks, dry shrubs, **blue and purple mushroom groups**, violet bushes and dark cave rocks. Recipes: `WP_TINT`.

## Performance notes
* Only the cells and props on screen are drawn (`visBox`, prop culling). Frame rate matches V11 in a headless test.
* Painted chunks that have not been seen for a while are dropped (`evictChunks`).
* Start-up is about 0.35 s slower (bigger map arrays).

## Not done yet / ideas
* The underground biome is a dark cavern floor with crystals and rocks only: no walls, ceilings or its own mobs.
* Mobs, turrets and walls work anywhere on the map, but mobs only spawn near the player and turrets (unchanged).
* Biome-specific mobs, sounds and weather are not wired up.

## Not verified
Headless Chromium only (no JavaScript errors across a scripted tour of all biomes, minimap jumps, the old-floor toggle and Scatter again); no live play session.
