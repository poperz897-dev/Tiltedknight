V12: see CHANGELOG_V12.md (192x192 map: forest hub + ice, desert, mushroom and underground biomes; minimap, keys 1-5).
V11: see CHANGELOG_V11.md (paths rebuilt on V10).

v7: see GEMINI_REFERENCE_RECONSTRUCTION.md. Ground now uses a baked, object-free copy of the Gemini image (PLB). The two supplied mushroom groups are assets/props/mushroom_group_left.png and mushroom_group_right.png.
This is a compact Gemini-upload copy: historical v5/v6 archive snapshots and old comparison screenshots were omitted to reduce upload size. The original full ZIP remains unchanged and retains those files.
v6 ground pass: default painted ground is now the 'Forest reference' look (Menu > Painted ground > Look). See GEMINI_REFERENCE_RECONSTRUCTION.md and docs/.

Painted ground (new, default):
- The floor is now one hand-painted ground with no tiles: an orange base with green patches whose edges are brushed, large soft light/dark clouds, brush strokes (bundles of bristle lines), speckles in clusters (some in the other colour on purpose), pebbles, grass marks and a few tiny flowers.
- It is painted in 8x8-tile chunks the first time you see them, from noise that depends only on world position, so chunks join with no seams and the same seed always gives the same map.
- Menu > Display > Floor: Painted ground | Old stone floor. The painted ground is flat, so digging is off while it is on; the old stone floor with its pits comes back with one click.
- Menu > Painted ground: orange colour, green colour, green amount, speckles, brush strokes, seed, New painting, Reset look. Every change repaints.
- The grey cover layer is gone (replaced by this).

TiltedKnight floor + walls

See HOW_TO_PREVIEW.txt for the Display menu, panning and how to add assets to the preview.

index.html      floor + walls app with side menu (open in any browser)
floor_only.html earlier floor-only version

WASD move, wheel zoom, Mine tool: left click mine / right click fill, Walls tool: click floor to place walls (R switches front-facing / side-facing), Tab hides menu, Delete removes selected wall. Walls have a colour (new-wall colour or per wall in the editor).
Hit tool: left click strikes, right click heavy blow. Walls break into pixels and crumble.
Wall outlines: Off (default) / At hit / All, in the Walls section or press O.
Pillars: full-thickness darker ends, thinner lighter middle (75% of a tile), much tougher. Toggle for new walls or per wall.
Wall types: Standard (3 long) and Pillar (5 long), picked with previews in the Walls section.
Turrets: stone plinth with moss, an iron mast that lifts the gun head off the floor, iron turntable, riveted bronze body with a flat armoured top plate (direction wedge, rear vents, bolts), amber crystal in a socket, twin barrels with brass bands; the visor glows amber with a target and the muzzles heat up when firing. Turrets only shoot mobs: each one picks the nearest mob it has a clear line to (walls in the way count as blocked, so walls are never shot at), leads a moving target a little, and holds fire and heading when there is no mob in sight. Turret tool, left click place, right click remove. Fire rate and damage in the Turret section.

Floor (new): index.html now draws the TiltedKnight stone-slab floor by default: the real floor atlas (plain, mossy and cracked slabs), the per-layer tints, rim and rubble pit walls and coloured ore, all ported from TerrainGenerator.cs / TileAtlas.cs. Menu > Floor switches back to the black and white look and holds the TerrainGenerator settings (pit amount, noise scale, flat radius, seed). floor_only.html is unchanged.

Mobs: green slimes drawn from your sprite sheets (idle/attack sheet + the palette-matched sleeping sheet), embedded in index.html. Frames were cut out of the sheets, the white background and baked-in ground shadow removed, the sleeping sheet's colours nudged to match the idle/attack sheet, and every frame scaled to the same body size (measured as silhouette mass, ignoring antenna, splash and zZ), anchored on the ground. The idle/attack sheet is normalised frame by frame because its rows were drawn at different sizes; the sleeping sheet is scaled as one block so its lying-down poses keep their shape. The game draws its own soft shadow, flips the sprite to face where it is heading, flashes white when hit and shows a health bar once hurt.

Behaviour:
- Awake: idles and wanders. Within 8 tiles of the player it runs at the player (each slime picks its own spot on a ring round the player). When it arrives, the last run frame goes straight to the 2nd frame of the attack sheet, then frames 3, 4, 5, then a short cooldown. The attack is animation only: the game has no player health yet.
- Passive behaviours (from your two extra sheets, colour-matched and size-normalised like the rest): now and then a calm, idle slime does one of three things. Stretch & shake (the stretching row, all 5 frames), hop (the hopping/frolicking row, all 5 frames; the shadow stays on the ground while the slime is in the air), or groom (one continuous 14-frame sequence: licking paw 5 frames, rubbing face frames 1-4, shake & reset 5 frames; the 5th rubbing-face frame is left out). Each is dropped straight away if the player comes within 8 tiles (it turns and chases) or the slime is shot.
- Shot while awake: the hurt frame. Health gone: the 3 melt frames of the hurt/defeat row, then it fades away.
- Sleep: from time to time a calm slime falls asleep (falling-asleep part 1, then part 2, then the sleeping loop with bubbles and zZ, each snoring frame held for about 1.25 s). It wakes up by itself after a while, but never if it is the last sleeper. If it is shot while asleep it jumps to frame 4 of the waking-up row, then frame 5 (same pose as attack frame 1), then carries on as normal.
- Generator (Menu > Mobs): at most 10 slimes alive (the hard cap, Max mobs slider is 1 to 10). New ones appear every few seconds at random spots around the turrets and the player. At least one slime is always asleep: if none is, a calm one nods off or a new sleeping one is spawned. Mob health (default 40) applies to newly spawned slimes. Spawn one / Remove mobs buttons.
- Turrets only shoot mobs they can see (sleeping ones included), never walls, and hold fire when there is none.


Grey cover layer + log preview (new):
- Menu > Display > Floor: Normal | Grey (Normal is the default): one flat layer of solid grey #362f3f, the exact background colour of the log sheet, drawn over every tile at first-floor level. Same tile size, no cutouts. Pits of every depth are filled while it is on (digging is paused) and come back when you untick it.
- Menu > Display > Logs and stumps preview (off by default): 5 stumps, 5 logs and 5 hollow logs scattered at random inside the current view. Drag any of them with the left mouse button (they lift and glow while held). Size slider, "Scatter again" and a show/hide tick. They do not block the player, mobs or bullets.
- The sprites are cut out of the preview sheet and embedded in index.html.


View + preview (updated):
- Drag the empty floor with the left mouse button (or hold the middle button) to pan the view around the map. A click without movement still uses the current tool. C or Home (or Menu > Display > Recenter) brings the view back to the player.
- Preview props live in the folder assets/props/ (stump.png, log.png, hollow.png) and are listed in assets/props/props.js. To preview a new asset: put the PNG in that folder and add one line to props.js. Or skip the editing: drop image files onto the game page, or use Menu > Display > Add images, and they are scattered and draggable straight away (not saved).
- Keep the folder structure when you move the game: index.html needs assets/props next to it. If the files are missing, copies built into index.html are used.


Player marker: hidden by default so it does not cover your work. Press P or tick Menu > Display > Show player marker to show it.
