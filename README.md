# Tiltedknight

This repo is now a **Unity project** (open the repo root in Unity Hub) with the original HTML/JS preview kept in `WebPreview/`.

## Open in Unity
1. Unity Hub > Add > Add project from disk > select this folder (the one containing `Assets/`, `Packages/`, `ProjectSettings/`).
2. `ProjectSettings/ProjectVersion.txt` asks for Unity 2022.3.62f1. If you have another version installed, pick it in the Hub dropdown (Unity will upgrade the project) or edit that file.
3. Open any scene (an empty one is fine) and press Play. `Assets/Scripts/Demo/SnowDemo.cs` builds the camera and bakes a patch of the frozen biome with the painted-snow look. The slider top-left sets the snow height.
4. After the first open, Unity creates `.meta` files next to every asset. Commit them (they are needed to keep references stable).

## What is ported so far
- `Core/Noise.cs`: hash / value noise / smoothstep, identical to the preview.
- `World/SnowField.cs`: snow painted with round brush dabs, each with its own height and a soft rounded slope; crisp painted slab look (lip, front face, foot line, contact shadow).
- `World/IceGround.cs`: frozen-biome ground colour.
These give the same numbers as the web preview (checked at the same world coordinates).

## Not ported yet
Other biomes, forest ground and grass blades, props, player, digging, walls, UI. The web preview in `WebPreview/` (open `WebPreview/index.html`) remains the reference for all of them.
