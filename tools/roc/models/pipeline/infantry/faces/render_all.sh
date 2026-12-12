#!/usr/bin/env bash
# head close-ups for every body x (current + 6 faces), 3 Blender at a time; ANGLE as $1
B=/nix/store/faknn1kn5qdqdya32qz0llxpqv6732aa-blender-5.2.3/bin/blender; A=$1; mkdir -p shots2
jobs=(); for k in infantry infjp reservist reservist2 marine marinesf sf4 sf2 assc_a assc_b; do for f in orig f1 f2 f3 f4 f5 f6; do jobs+=("$k $f"); done; done
i=0; for j in "${jobs[@]}"; do set -- $j; nice $B -b -P tools/render_head.py -- out2/roc_$1_$2_0.fas shots2/$1_$2_$A.png $A 0.75 >/dev/null 2>&1 & i=$((i+1)); [ $((i%3)) = 0 ] && wait; done; wait; echo RENDERDONE $A
