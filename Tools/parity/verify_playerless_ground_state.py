#!/usr/bin/env python3
"""Guard the playerless editor against treating a missing PlayerController as COVER=true."""
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]


def read(path: str) -> str:
    return (ROOT / path).read_text(encoding="utf-8")


controller = read("Assets/Scripts/Gameplay/GameController.cs")
rig = read("Assets/Scripts/Map/MapCameraRig.cs")
scatter = read("Assets/Scripts/Map/WorldPropScatter.cs")
player = read("Assets/Scripts/Gameplay/PlayerController.cs")

checks = {
    "PlayerController.Position cannot read an uninitialised GameWorld":
        "EnsureWorld();\n                GameWorld current = World;" in player
        and "if (world == null) world = new GameWorld();" in player,
    "MapCameraRig only reads PlayerController.Position after checking the component is active":
        "follow.isActiveAndEnabled" in rig
        and "follow.gameObject.activeInHierarchy" in rig
        and "return follow.Position;" in rig
        and "public Vector2 NavigationPosition" in rig,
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
    "playerless world draws the browser's hidden-by-default position marker":
        "BuildPlayerMarker();" in controller
        and "UpdatePlayerMarker();" in controller
        and "const float groundY = 0f;" in controller
        and "showPlayerMarker" in controller,
    "playerless marker retains the browser ring and pole dimensions":
        "const int ringSegments = 20;" in controller
        and "const float ringRadius = .25f, lift = .02f, poleHeight = .9f;" in controller,
    "playerless marker's white outlines stay two screen pixels wide":
        "2f/pixelsPerWorld" in controller
        and "rig.ProjectWorldToScreen(markerPosition, groundY)" in controller
        and "playerMarkerRingLine.widthMultiplier = lineWidth" in controller
        and "playerMarkerPoleLine.widthMultiplier = lineWidth" in controller,
    "P and the Display panel control the playerless marker":
        "player == null && Input.GetKeyDown(KeyCode.P)" in controller
        and 'GUILayout.Toggle(showPlayerMarker, " Show player marker (P)")' in controller
        and "Player: not implemented yet" not in controller,
    "playerless marker renderer releases its mesh and runtime materials":
        "if (playerMarkerRoot != null) Destroy(playerMarkerRoot);" in controller
        and "if (playerMarkerMesh != null) Destroy(playerMarkerMesh);" in controller
        and "if (playerMarkerBlack != null) Destroy(playerMarkerBlack);" in controller
        and "if (playerMarkerWhite != null) Destroy(playerMarkerWhite);" in controller,
    "GameController has one teardown method for marker and imported image resources":
        controller.count("void OnDestroy()") == 1
        and "if (playerMarkerMesh != null) Destroy(playerMarkerMesh);" in controller
        and "foreach (var set in addedPropSets)" in controller
        and "addedPropSets.Clear();" in controller,
    "optional PlayerController releases its generated marker mesh and materials":
        player.count("void OnDestroy()") == 1
        and "if (markerMesh != null) Destroy(markerMesh);" in player
        and "if (markerBlackMaterial != null) Destroy(markerBlackMaterial);" in player
        and "if (markerWhiteMaterial != null) Destroy(markerWhiteMaterial);" in player,
}

failed = [name for name, ok in checks.items() if not ok]
for name, ok in checks.items():
    print(("PASS" if ok else "FAIL") + ": " + name)
print(f"\n{len(checks) - len(failed)}/{len(checks)} playerless world-state checks passed.")
raise SystemExit(1 if failed else 0)
