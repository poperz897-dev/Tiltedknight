#!/bin/bash
# usage: Tools/parity/run_gameplay_parity.sh  (needs node, mono-mcs). Runs the real JS dig/wall/move code and the C# port, diffs the traces.
set -e; cd "$(dirname "$0")"; R=../../Assets/Scripts
node gameplay_parity_js.js
mcs -out:gameplay_parity.exe GameplayParity.cs $R/Core/Noise.cs $R/World/BiomeWorld.cs $R/World/ForestGround.cs $R/World/WorldGround.cs $R/Gameplay/GameWorld.cs $R/Gameplay/Crumble.cs $R/Gameplay/Mobs.cs
mono gameplay_parity.exe gameplay_cs.txt
python3 - <<'PY'
js=open('gameplay_js.txt').read().split('\n'); cs=open('gameplay_cs.txt').read().split('\n')
bad=[(i,a,b) for i,(a,b) in enumerate(zip(js,cs)) if a!=b]
print('lines',len(js),len(cs),'mismatches',len(bad)+abs(len(js)-len(cs)))
for i,a,b in bad[:5]: print(i,'JS:',a[:120],'\n  CS:',b[:120])
raise SystemExit(1 if bad or len(js)!=len(cs) else 0)
PY
