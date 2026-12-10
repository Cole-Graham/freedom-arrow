#!/usr/bin/env bash
G=/home/sam/.steam/steam/steamapps/common/broken_arrow; B=/home/sam/ba-native/test-backup-1209
cp -p $B/units.json $B/turrets.json $G/UserData/FreedomArrow/constants/; cp -p $B/models.json $G/UserData/FAModels/models.json
cp -p $B/skin-donors.json $G/UserData/FreedomArrow/; cp -p $B/payload-manifest.json $B/pla-package-manifest.json $G/UserData/FreedomArrow/; cp -p $B/FAModels.dll $G/Mods/FAModels.dll; cp -p $B/FAAssets-manifest.json $G/UserData/FAAssets/manifest.json; rm -f $G/Mods/FANative.dll $G/Mods/FAFrameLog.dll; rm -rf $G/UserData/FreedomArrow/Native; echo reverted
