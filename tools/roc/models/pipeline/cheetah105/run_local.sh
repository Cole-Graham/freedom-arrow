#!/usr/bin/env bash
# Cheetah 105 5-step look bake on the deck CPU (Vengeance had Broken Arrow open, 9 Dec 15:4x). One Blender at a time, nice, 6 threads.
cd "$(dirname "$0")"; B=/nix/store/faknn1kn5qdqdya32qz0llxpqv6732aa-blender-5.2.3/bin/blender; : > progress.txt
while read k fam tn base; do b=${base%.png}
  case $k in look) o=out/$base;; mask) o=mraw/$base;; nrm) o=nrm/${b}_n.png;; esac; [ -s $o ] && { echo "$k $base skip" >> progress.txt; continue; }
  case $k in
   look) EDGE=0.9 BEVEL=0.02 AO_MIN=0.6 AO_DIST=0.08 nice -n 15 timeout 3600 $B -b -t 6 -P tools/vanilla_look.py -- $PWD/in/$fam $tn $PWD/in/$base $PWD/out/$base 0 > logs/look_$b.log 2>&1;;
   mask) EDGE=1.0 BEVEL=0.02 nice -n 15 timeout 3600 $B -b -t 6 -P tools/vanilla_mask.py -- $PWD/in/$fam $tn $PWD/in/$base $PWD/mraw/$base 0 > logs/mask_$b.log 2>&1;;
   nrm)  nice -n 15 timeout 3600 $B -b -t 6 -P tools/normal_bake.py -- $PWD/in/$fam $tn $PWD/in/$base $PWD/nrm/${b}_n.png > logs/nrm_$b.log 2>&1;;
  esac; echo "$(date +%T) $k $base $(grep -h -o 'NBDONE\|DONE\|Error.*' logs/${k}_$b.log | head -1)" >> progress.txt
done < jobs.txt; echo ALLDONE >> progress.txt
