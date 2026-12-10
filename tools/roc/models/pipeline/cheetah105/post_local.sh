#!/usr/bin/env bash
# post.sh for a deck-CPU batch (no rsync): masks (mkmask.py), lighten.py (at most 8% darker), blended normals (blendn.py), .fat files.
set -e; D=$(cd "$(dirname "$0")" && pwd); V=$D/../../vanilla-look-1127; P=$D/../../pla-0.9/armory-opt/.venv/bin/python; cd $D
$P -I $V/mkmask.py $D/mraw $D/in $D/mask > mask.log
rm -rf out_dark mask_dark; $P $D/../lighten.py $D > lighten.log
$P -I $V/blendn.py $D/in $D/nrm $D/nrm2 > blendn.log
rm -rf png fat; mkdir -p png fat; cp out/*.png mask/*.png nrm2/*.png png/; ls png > list.txt
for k in 0 1 2 3; do $P $D/../../pla-0.9/fat-all/conv.py list.txt png fat $k 4 > conv$k.log 2>&1 & done; wait
echo "colour $(ls out | wc -l) mask $(ls mask | wc -l) normal $(ls nrm2 | wc -l) fat $(ls fat | wc -l)"
