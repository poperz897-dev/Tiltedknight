#!/bin/bash
# usage: Tools/parity/run_ground_parity.sh   (needs node+playwright, mono-mcs)
set -e; cd "$(dirname "$0")"; R=../../Assets/Scripts; D=../../Assets/Data
(cd ../../WebPreview && python3 -m http.server 8765 >/dev/null 2>&1 & echo $! > /tmp/srv.pid); sleep 1
NODE_PATH=${NODE_PATH:-/opt/npm-tools/node_modules} node ground_parity_js.js; kill $(cat /tmp/srv.pid) 2>/dev/null || true
mcs -out:ground_parity.exe GroundParity.cs $R/Core/Noise.cs $R/World/BiomeWorld.cs $R/World/ForestGround.cs $R/World/WorldGround.cs
mono ground_parity.exe $D/ForestClearingBake.json $D/ForestRefBake.json ground_points.csv ground_actual.csv shade_points.csv shade_actual.csv && python3 compare_ground.py
