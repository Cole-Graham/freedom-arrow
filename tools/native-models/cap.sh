#!/usr/bin/env bash
# cap.sh OUTDIR "name x y" ... : click each Armory card (screenshot coords, 1568-wide) and save a screenshot
D=$1; shift; mkdir -p $D
for c in "$@"; do set -- $c; x=$(( $2 * 612 / 1000 )); y=$(( $3 * 612 / 1000 ))
  virgil-vengeance input --into "BrokenArrow" move $x $y >/dev/null 2>&1 && virgil-vengeance input --into "BrokenArrow" click >/dev/null 2>&1; sleep 8
  p=$(virgil-vengeance shot active 2>&1 | grep -o "/[^ ]*\.png" | tail -1); cp "$p" $D/$1.png; echo "$1"; done
