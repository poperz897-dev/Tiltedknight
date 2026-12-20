# V14b - snow repainted with a round brush (fixes the V14 problems)
* Snow is now painted with round, slightly oval brush dabs (biomes.js: dabsIn / snowH). Each dab is a soft dome whose height falls smoothly to zero at its rim, so the edge tilts down gently. Dabs that touch merge. No lattice, so no square edges.
* New slider: Display > "Snow height (tiles)" sets how tall the painted snow is (default 0.26).
* Slope lighting (lit rim on the light side, darker blue-grey on the far side) is baked into the ground colour per pixel instead of drawn per quad, so it follows the round edge.
* Removed: the snow bank along the forest/ice border (it read as a river), the bright "lip" (the white mist), the curly crack lines (they read as streams). Bare ice is paler and frosted, not saturated blue, so it no longer looks like water.
* Dabs only exist deep inside the ice biome; sparkle dots stay off the forest edge.
* Kept: V13 grass blades, snow-grass blades, ice crystals/drifts, big map, biome blends.

## V14c - snow slab painted into the ground (matches the reference art)
* The snow is no longer built from mesh pieces (those caused the stair-step edges and seam dashes). The ground mesh stays flat; the raised-slab look is baked into the ground texture per pixel: crisp wobbly outline, lit white lip, puffy top, blue-grey front face with a darker foot line, soft contact shadow on the ice.
* Outlines are lobed and irregular (two-octave wobble), patches are fewer so the ice shows between them.
* Snow height slider still sets the thickness of the side face and how high actors stand on the snow.
