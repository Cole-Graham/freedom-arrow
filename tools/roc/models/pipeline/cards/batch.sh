#!/usr/bin/env bash
# batch.sh NAME... : full + vehicle-only render per ground model, 2 at a time, then the card set. ENV per model from the table below.
cd "$(dirname "$0")";BL=/nix/store/faknn1kn5qdqdya32qz0llxpqv6732aa-blender-5.2.3/bin/blender;MD=../../veh/models
PY=/nix/store/00dsik9nawmyscdmpg0m64yfcfxpg548-python3-3.13.13-env/bin/python3
declare -A EX=([m41d]="SCALE=1.4" [tb2000]="YAW=180" [cm34]="YAW=180" [hf2e]="WIDE=1.6" [lsw2]="WIDE=1.45")
one(){ n=$1; e="FIXED=1 SAMPLES=48 WIDE=1.3 ${EX[$n]}"
  env $e timeout 1200 nice -n 10 $BL -b -noaudio -t 4 --python render2.py -- $MD/m_roc_${n}_static.fam g/$n.png > g/$n.log 2>&1
  env $e NOCATCH=1 timeout 1200 nice -n 10 $BL -b -noaudio -t 4 --python render2.py -- $MD/m_roc_${n}_static.fam g/${n}_basic.png > g/${n}_b.log 2>&1
  env $e $PY comp2.py $n >> g/comp.log 2>&1; echo "$(date +%T) done $n $(grep -h dims_game g/$n.log)"; }
for n in "$@"; do
  while [ "$(jobs -rp | wc -l)" -ge 2 ]; do sleep 5; done
  one $n &
done; wait; echo ALL DONE
