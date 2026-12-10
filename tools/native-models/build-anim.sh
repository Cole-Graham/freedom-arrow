#!/usr/bin/env bash
# BA Codex 9 Dec 2026 (Osama: "Just build it and ignore the animations"): PLA2 + USRU2 = models with moving parts, built static (flat).
set -u; cd ~/ba-native; U=~/Unity/Hub/Editor/6000.3.24f1/Editor/Unity
python3 ~/ba-build/copy_templates.py ~/ba-native/rip-all/ExportedProject/Assets ~/ba-native/fa-native/Assets @pla2-templates.txt | tail -1
python3 ~/ba-build/copy_templates.py ~/ba-native/rip-all/ExportedProject/Assets ~/ba-native/fa-native/Assets @usru2-templates.txt | tail -1
for set in PLA2 USRU2; do low=$(echo $set | tr A-Z a-z)
  rm -rf fa-native/Assets/FA/$set fa-native/Assets/FA/$set.meta fa-native/ServerData/FA_$set
  FA_SET=$set FA_UNITS=$HOME/ba-native/$low-config.json FA_IN=$HOME/ba-native/in/$low timeout 12000 $U -batchmode -nographics -quit -buildTarget StandaloneWindows64 \
    -projectPath ~/ba-native/fa-native -executeMethod FANative.BuildRocNative.Run -logFile ~/ba-native/build-$low.log
  echo "$set rc=$? $(grep -o "FANATIVE build error='[^']*'" build-$low.log | tail -1) $(du -sh fa-native/ServerData/FA_$set | cut -f1) $(wc -l < fa-native/ServerData/FA_$set/addresses.txt)" >> build-anim.status
done; echo ALLDONE >> build-anim.status
