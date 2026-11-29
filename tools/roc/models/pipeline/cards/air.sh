#!/usr/bin/env bash
# air.sh: aircraft cards. Fighters share one fixed camera (scale calibrated on the F-16A = vanilla F-16C card, ~560 px); C-130HE, EC225 and
# Chung Hsiang II are framed like their vanilla parent cards (C-130J ~780 px, Mi-38T ~630 px, Forpost ~470 px).
cd "$(dirname "$0")";BL=/nix/store/faknn1kn5qdqdya32qz0llxpqv6732aa-blender-5.2.3/bin/blender;MD=../../veh/models
PY=/nix/store/00dsik9nawmyscdmpg0m64yfcfxpg548-python3-3.13.13-env/bin/python3
FJ="FIXED=1 D=19.5 CH=6.1 TG=1.5 AZ=-50"
declare -A EX=([f16a]="$FJ" [f5f]="$FJ" [fck1]="$FJ" [mirage]="$FJ" [c130]="AZ=-50 DIST=1.1 EL=1.0 TGT=0.3" [ec225]="AZ=-50 DIST=1.3 EL=1.0 TGT=0.35" [chx2]="AZ=-50 DIST=1.3 EL=1.4 TGT=0.3")
one(){ n=$1; e="SAMPLES=48 ${EX[$n]}"
  env $e timeout 1200 nice -n 10 $BL -b -noaudio -t 4 --python render2.py -- $MD/m_roc_${n}_static.fam g/$n.png > g/$n.log 2>&1
  env $e NOCATCH=1 timeout 1200 nice -n 10 $BL -b -noaudio -t 4 --python render2.py -- $MD/m_roc_${n}_static.fam g/${n}_basic.png > g/${n}_b.log 2>&1
  echo "$(date +%T) rendered $n $(grep -h dims_game g/$n.log)"; }
for n in "$@"; do
  while [ "$(jobs -rp | wc -l)" -ge 2 ]; do sleep 5; done
  one $n &
done; wait
# fighters: K/X/Y from the F-16A fit, reused for the other fighters so relative sizes stay true
read K X Y < <(FIT=560,368,330 $PY comp2.py f16a | awk '/fit K/{print $4,$6,$8}')
for n in f5f fck1 mirage; do [ -f g/${n}_basic.png ] && $PY comp2.py $n $K $X $Y; done
[ -f g/c130_basic.png ] && FIT=780,408,350 $PY comp2.py c130
[ -f g/ec225_basic.png ] && FIT=630,404,350 $PY comp2.py ec225
[ -f g/chx2_basic.png ] && FIT=480,404,330 $PY comp2.py chx2
echo AIR DONE
