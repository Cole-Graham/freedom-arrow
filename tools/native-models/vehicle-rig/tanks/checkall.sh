cd "$(dirname "$(readlink -f "$0")")"; B=/nix/store/faknn1kn5qdqdya32qz0llxpqv6732aa-blender-5.2.3/bin/blender
for k in abramsx chal2 k2 leclerc leo2a6 leo2a7 m1e3 m48a5k type10 type16 type90; do nice -n 15 $B -b --python check_plates.py -- "$PWD" $k l0 l1 l2 > $k/check.log 2>&1; echo "== $k"; grep -E "=== CHECK|=== MEMORY|FAIL" $k/check.log | cut -c1-200; done; echo ALL
