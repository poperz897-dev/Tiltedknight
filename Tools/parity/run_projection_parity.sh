#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")"
ROOT=../..
(cd "$ROOT/WebPreview" && python3 -m http.server 8765 >/dev/null 2>&1 & echo $! > /tmp/tk-projection-server.pid)
trap 'kill "$(cat /tmp/tk-projection-server.pid)" 2>/dev/null || true' EXIT
sleep 1
NODE_PATH=${NODE_PATH:-/opt/npm-tools/node_modules} node projection_parity_js.js
mcs -out:projection_parity.exe ProjectionParity.cs "$ROOT/Assets/Scripts/Map/WorldProjectionMath.cs"
mono projection_parity.exe projection_cases.csv
