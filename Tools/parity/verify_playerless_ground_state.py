#!/usr/bin/env python3
"""Guard the playerless editor against treating a missing PlayerController as COVER=true."""
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]


def read(path: str) -> str:
    return (ROOT / path).read_text(encoding="utf-8")


controller = read("Assets/Scripts/Gameplay/GameController.cs")
rig = read("Assets/Scripts/Map/MapCameraRig.cs")
scatter = read("Assets/Scripts/Map/WorldPropScatter.cs")

checks = {
    "GameController exposes the active GameWorld without manufacturing a Player":
        "public GameWorld WorldState { get { return W; } }" in controller,
    "MapCameraRig resolves GameController world state before optional player fallback":
        "worldController.WorldState" in rig and "if (follow != null && follow.isActiveAndEnabled" in rig,
    "MapCameraRig uses the active COVER state for every prop and shadow elevation path":
        rig.count("bool cover = PaintedGroundActive;") == 4
        and "GroundElevation.YAt(centerX, centerZ, PaintedGroundActive)" in rig
        and "GroundElevation.YAt(centerX, centerZ, PaintedGroundActive)+.02f" in rig,
    "MapCameraRig no longer equates a missing player with painted ground":
        "follow == null || follow.World == null || follow.World.COVER" not in rig,
    "WorldPropScatter takes COVER from the camera's active world state":
        "if (rig != null) return rig.PaintedGroundActive;" in scatter
        and scatter.count("bool cover = PaintedGroundActive;") == 2,
    "WorldPropScatter no longer equates a missing player with painted ground":
        "player == null || player.World == null || player.World.COVER" not in scatter,
    "GameController continues to use the playerless navigation anchor as the logical world position":
        "Vector2 logicalPosition = rig.NavigationPosition;" in controller
        and "W.plX = logicalPosition.x;" in controller
        and "W.plZ = logicalPosition.y;" in controller,
}

failed = [name for name, ok in checks.items() if not ok]
for name, ok in checks.items():
    print(("PASS" if ok else "FAIL") + ": " + name)
print(f"\n{len(checks) - len(failed)}/{len(checks)} playerless world-state checks passed.")
raise SystemExit(1 if failed else 0)
