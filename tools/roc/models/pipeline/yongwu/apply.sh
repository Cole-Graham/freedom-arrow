#!/usr/bin/env bash
# Apply the Yongwu / M60A3 MLU turret finish (it overwrites 62 staged and 62 source files). Approved by Lateralus 20 Dec 2026 12:04 PST (#roc)
# and run 20 Dec 12:10 PST. That yes covers these files only.
# Old files are copied to backup-<time>/ first. Revert: cp -a backup-<time>/stage/. $ST/ ; cp -a backup-<time>/src/<slug>/. $R/<slug>/ ; and
# delete the 4 added m_roc_yongwu*_static_tex{8,10}_{n,mask}.fat files in both places.
set -euo pipefail
W=/home/sam/tars/work/ba-dev/replicas/codex/work; ST=$W/build-inputs/roc-stage/UserData/FAModels; R=$W/roc-20261125; H=$W/yongwu-turret-1220
B=$H/backup-$(date +%Y%m%d-%H%M%S); mkdir -p $B/stage
for f in $H/final/stage/*; do n=$(basename $f); [ -f $ST/$n ] && cp -a $ST/$n $B/stage/; done
for s in yongwu yongwu2; do mkdir -p $B/src/$s; for f in $H/final/src/$s/*; do n=$(basename $f); [ -f $R/$s/$n ] && cp -a $R/$s/$n $B/src/$s/; done; done
cp $H/final/stage/* $ST/; for s in yongwu yongwu2; do cp $H/final/src/$s/* $R/$s/; done
for f in $H/final/stage/*; do cmp -s $f $ST/$(basename $f) || { echo "MISMATCH $f"; exit 1; }; done
echo "applied; backup in $B ($(ls $B/stage | wc -l) stage files)"
