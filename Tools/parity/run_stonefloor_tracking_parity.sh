#!/usr/bin/env bash
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
TMP="$(mktemp -d)"
trap 'rm -rf "$TMP"' EXIT
cd "$ROOT/Tools/parity"
mcs -out:"$TMP/stonefloor_tracking.exe" StoneFloorViewTrackingParity.cs ../../Assets/Scripts/Gameplay/StoneFloorViewTracking.cs
mono "$TMP/stonefloor_tracking.exe"
