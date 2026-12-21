# Tiltedknight

This repo is now a **Unity project** (open the repo root in Unity Hub) with the original HTML/JS preview kept in `WebPreview/`.

## Open in Unity
1. Unity Hub > Add > Add project from disk > select this folder (the one containing `Assets/`, `Packages/`, `ProjectSettings/`).
2. `ProjectSettings/ProjectVersion.txt` asks for Unity 2022.3.62f1. If you have another version installed, pick it in the Hub dropdown (Unity will upgrade the project) or edit that file.
3. Open the generated `Assets/Scenes/TK_Map.unity` scene and press Play. On first project import, the editor map builder creates this scene from the original map data. If it has not appeared, wait for Unity to finish importing, then run **Tilted Knight > Build MAP scene (rebuild)**.
4. Do not press Play in an empty `Untitled` scene: the frozen-biome `SnowDemo` is an optional isolated test and no longer auto-launches.

## What is inside Assets/ (everything from the web preview is reachable from Unity)
- `Art/`: all props, cutouts, ground sheets, mushrooms and the reference images (same sub-folders as the preview). Imported automatically as Sprites (`Editor/ArtImportSettings.cs`).
- `Art/Extracted/`: art that was hidden inside the HTML/JS as text: 29 grass-blade sprites + `Blades/blades_meta.json`, stump/log/hollow props, `Sheets/tile_atlas.png`, `Sheets/sprite_sheet.png` (creature animations).
- `Data/ForestClearingBake.json`: the baked forest-clearing ground data.
- `WebSource/`: readable copies of the game logic (`index_game_logic.html.txt`, `biomes.js.txt`, `props_world.js.txt`, ...) to port from. The runnable originals stay in `WebPreview/`.
- `Docs/`: changelogs and notes.
(The images exist twice, here and in `WebPreview/assets`, so the web preview keeps running on its own.)

## What is ported so far
- `Core/Noise.cs`: hash / value noise / smoothstep, identical to the preview.
- `World/SnowField.cs`: snow painted with round brush dabs, each with its own height and a soft rounded slope; crisp painted slab look (lip, front face, foot line, contact shadow).
- `World/IceGround.cs`: frozen-biome ground colour.
These give the same numbers as the web preview (checked at the same world coordinates).

## Player (this commit)
`Gameplay/PlayerController.cs` is the web game's player: WASD/arrows via the ported `GameWorld.Move`, and the original's black ring + white pole marker (hidden by default, P toggles). The web game has no player sprite or animation, so none was added. `MapCameraRig.follow` makes the camera follow it (drag = pan, C/Home = recentre). Rebuild the scene with *Tilted Knight > Build MAP scene (rebuild)*. Not yet verified inside the Unity editor.

## Tools, walls, HUD and menu (second commit)
`Gameplay/WallRenderer.cs` draws the walls like `drawBox()` (front/back faces x0.8, sides x0.6, top x1.0 of the wall colour; pillar walls = post, span, post). `Gameplay/GameController.cs` is the web game's tool layer: Mine tool (left dig / right fill through `GameWorld.Dig`), Walls tool (click floor = place, click wall = select, right click = delete, dashed placement preview and selection box), wall type / direction (R) / length / thickness / height / colour, Add wall at player, Remove all, Colour all, the five room presets, wall list and inspector (X, Z, H, W, D, pillars, colour, Rotate 90, Duplicate), the Painted ground switch, and the HUD (backpack + tool line). Keys: Tab menu, H HUD, R direction, Delete/Backspace delete wall.
Differences from the browser: numeric fields are +/- steppers, colours are hex text fields, selection/preview lines are world-space dashes.

## Hit + Turret tools, crumbled walls, debris, bullets, turrets, slimes (third commit)
The C# logic for crumbling, mobs, turrets and bullets already existed (`Crumble.cs`, `Mobs.cs`, parity-tested against the JS); this commit draws it and wires the input.
- `Gameplay/GameController.cs`: Hit tool (left = strike, right = heavy blow x2.2; the first hit on an intact wall turns it into pixels and the strike lands next frame, like the JS `pend`), Turret tool (left place, right remove), the per-frame `GameWorld.Tick` (collapse, doWake, stepMobs, stepTurrets, physics), HUD lines for both tools, menu sections Crumble (pixels/tile, toughness, blow power, repair wall, repair all, clear debris), Turrets (firing, shots/s, damage, clear) and Mobs (generator, max, interval, health). Picking is analytical (`VoxPick.cs`: nearest of ground cell, standing pixel, intact wall box, debris cube, turret along the mouse ray) instead of the JS hit-polygon list.
- `Gameplay/CrumbleRenderer.cs`: standing pixels of crumbled walls (front/back x0.8, sides x0.6, top x1.0, no bottom, hidden faces skipped), debris cubes, turret bullets. `WallRenderer` now skips bodies that have crumbled.
- `Gameplay/TurretRenderer.cs`: `drawTurret` and its helpers (plinth courses + moss, iron mast, brass collars, turntable, bronze body, twin barrels with bands and firing glow + muzzle flash, visor slit, crystal, hatch plate, studs).
- `Gameplay/MobRenderer.cs` + `MobSpriteMeta.cs` (generated from the JS `SM` table, 57 frames): slime billboards from `Art/Extracted/Sheets/sprite_sheet.png`, mirrored by heading, round contact shadow, white hurt flash, death fade, wobble frames, health bar.
- Not drawn yet from these systems: pixel outline modes (key O), mortar outlines/seams on the plinth, crystal glow gradient, hatch outlines.

## Not ported yet
Stone-floor pit rendering (digging only changes data while the painted ground is on or off), player ground-elevation offset (dip + snow), props drag/menu, floor/camera/biome menu sections, copy-layout-as-JSON. Nothing in this commit has been run inside the Unity editor.

## Browser-to-Unity ground parity check

The ground maths has a browser-vs-C# regression test. It samples the original preview at 5,000 deterministic world positions across the clearing, forest hub, all biomes and biome blends, then compares the six forest/world RGB channels against the Unity C# implementation.

Run it locally from the repository root with Node.js, Python 3, Playwright Chromium and Mono (mcs/mono):

```bash
bash Tools/parity/run_ground_parity.sh
```

The same check runs automatically on pushes to main and pull requests through the Ground parity GitHub Actions workflow. This verifies the procedural ground colour port; it does not replace opening the Unity project, checking the scene in Play mode, or building a standalone player.
