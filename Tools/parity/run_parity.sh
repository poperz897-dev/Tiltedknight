#!/bin/bash
# usage: Tools/parity/run_parity.sh   (needs node+playwright, mono-mcs)
set -e; cd "$(dirname "$0")"; R=../../Assets/Scripts
(cd ../../WebPreview && python3 -m http.server 8765 >/dev/null 2>&1 & echo $! > /tmp/srv.pid); sleep 1
NODE_PATH=${NODE_PATH:-/opt/npm-tools/node_modules} node biome_parity_js.js; kill $(cat /tmp/srv.pid) 2>/dev/null || true
mcs -out:parity.exe BiomeParity.cs $R/Core/Noise.cs $R/World/BiomeWorld.cs $R/World/ForestGround.cs $R/World/WorldGround.cs
mono parity.exe points.csv actual.csv && python3 compare.py
