# V14 - bigger organic map, snow biome with its own (subtle) height layer
* Map 192 -> 640 tiles. Biomes are rounded irregular regions (no wedges), borders blend over ~36 tiles. Keys 1-5 jump into each biome.
* Depth system speed-up: only the clearing area is computed (buildDip), so the huge map loads as fast as before.
* Snow biome: pale cyan frozen ice, round snow patches on top with bare-ice patches between them, white dots.
* Snow HEIGHT layer: snow is raised ~0.26 tile (SNOW_UP in biomes.js), crisp round edge with a blue-grey side face and a bright rim, soft contact shadow. Uses the existing height mechanism (P() projection); edge tiles are drawn as 6x6 pieces with flat runs merged.
* Actors only feel a smoothed version of the height (snowElev), collision is untouched, so there is no wobble.
* Snow blades: forest blade shapes as flat silhouettes (no outline, no green), only on snow.
* No props at all in the snow biome. Other biomes: prop caps x9, density up.
