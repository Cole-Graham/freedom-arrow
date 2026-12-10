#!/usr/bin/env bash
# BA Codex 9 Dec 2026: rebuild the ROC, PLA and USRU native sets with per-material mesh merging (Osama: "do another set of optimization").
# The unmerged outputs are kept in ~/ba-native/unmerged for comparison.
set -u; cd ~/ba-native; mkdir -p unmerged
U=~/Unity/Hub/Editor/6000.3.24f1/Editor/Unity
for set in ROC PLA USRU; do
  low=$(echo $set | tr A-Z a-z)
  [ -d unmerged/FA_$set ] || mv fa-native/ServerData/FA_$set unmerged/FA_$set
  rm -rf fa-native/Assets/FA/$set fa-native/Assets/FA/$set.meta fa-native/ServerData/FA_$set
  case $set in ROC) cfg=units-config.json; in=in/roc-all;; *) cfg=$low-config.json; in=in/$low;; esac
  FA_SET=$set FA_UNITS=$HOME/ba-native/$cfg FA_IN=$HOME/ba-native/$in timeout 9000 $U -batchmode -nographics -quit -buildTarget StandaloneWindows64 \
    -projectPath ~/ba-native/fa-native -executeMethod FANative.BuildRocNative.Run -logFile ~/ba-native/build-merged-$low.log
  echo "$set rc=$? $(grep -o "FANATIVE build error='[^']*'" build-merged-$low.log | tail -1) $(du -sh fa-native/ServerData/FA_$set | cut -f1)" >> build-merged.status
done
echo ALLDONE >> build-merged.status
