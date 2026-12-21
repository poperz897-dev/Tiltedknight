TILTED KNIGHT - FULL MAP IN UNITY
=================================

INSTALL (this repo)
 The map is already part of the project: scripts, WorldProps.json and the editor tools are committed. The ~82 MB of map images
 (ground + prop sprites) are inside TiltedKnight_Unity_Map.zip in the project root (Git LFS). Run  git lfs pull  once, then open the
 project in Unity 2022.3. On first open it unpacks the images into Assets/MapBake and builds Assets/Scenes/TK_Map.unity by itself
 (about a minute). Press Play.
 If something does not appear:  menu  Tilted Knight > Extract map images from zip   and   Tilted Knight > Build MAP scene (rebuild).

CONTROLS (Play mode)
 WASD / arrows = move     left-drag or middle mouse = pan     right click = current tool action     mouse wheel = zoom
 T = tilted game camera <-> top-down       1-5 = Forest / Ice / Desert / Mushroom / Cave
 0 = spawn      G = berry grove      H = props on/off      J = hub detail on/off      F1 = hide help
 L = live ground: paints a 64 x 64 tile window around the screen centre from the C# Stage 1 + Stage 2 ground code
     (BiomeWorld / ForestGround / WorldGround) on top of the baked ground, to compare the two. Colour only.
 The HUD also shows the biome at the screen centre, computed by the C# biome code (Stage 1).

WHAT IS IN IT (all taken from the running web game, not re-drawn)
 * The whole 640 x 640 tile world, painted ground included (soil, speckles, pebbles, grass marks, blades,
   shrubs, mushrooms, the dirt clearing and paths, painted snow patches, biome blends):
     - everywhere at 8 px per tile (25 images)
     - the hub around spawn / clearing / berry grove (144 x 144 tiles) at 32 px per tile (9 images)
 * All 4,544 props at their exact positions and sizes, including the hand-placed berry grove, camps and
   world scatter. 73 sprite types, including the 20 biome variants the game only recolours in memory at
   load time (bleached/scorched/cave/violet versions) - these never existed as files before.
 * Forest props carry the game's ground-shade tint (1,504 of them); mushroom groups and berry bushes
   have the soft contact shadow (635).
 * The game's own camera: perspective, FOV 22, floor angle 44, distance 36. 1 tile = 1 Unity unit.
   I checked the maths against the game: spawn, +x, +z and the grove land on the same screen pixels.

NOT IN IT (be aware)
 * Slimes and the player, digging, walls, HUD - this is the MAP only.
 * The ground is baked, not generated live. Hub = half the game's native detail, rest = an eighth, so
   zooming far into the far biomes looks softer than the web game.
 * The stone-slab/pit floor mode of the old prototype and the live snow-edge lip are not part of the bake.
 * Region seams: ground is cut into square images; a hairline can show at a seam on some GPUs.

BAKE FILES
 Assets/MapBake/WorldProps.json   every prop + camera + jump points (written by the bake)
 Assets/MapBake/Ground/           painted ground images
 Assets/MapBake/Props/            prop sprites (pivot = ground contact point)
