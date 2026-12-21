#!/bin/bash
# usage: Tools/parity/run_crumble_parity.sh  (node + mono-mcs). Real JS crumble physics vs C# port, seeded RNG.
set -e; cd "$(dirname "$0")"; R=../../Assets/Scripts
node crumble_parity_js.js
mcs -out:crumble_parity.exe CrumbleParity.cs $R/Core/Noise.cs $R/World/BiomeWorld.cs $R/World/ForestGround.cs $R/World/WorldGround.cs $R/Gameplay/GameWorld.cs $R/Gameplay/Crumble.cs $R/Gameplay/Mobs.cs
mono crumble_parity.exe crumble_cs.txt
python3 - <<'PY'
js=open('crumble_js.txt').read().split('\n'); cs=open('crumble_cs.txt').read().split('\n')
bad=[(i,a,b) for i,(a,b) in enumerate(zip(js,cs)) if a!=b]
print('lines',len(js),len(cs),'mismatches',len(bad)+abs(len(js)-len(cs)))
for i,a,b in bad[:4]: print(i,'JS:',a[:150],'\n  CS:',b[:150])
raise SystemExit(1 if bad or len(js)!=len(cs) else 0)
PY
