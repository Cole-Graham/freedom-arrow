#!/usr/bin/env bash
# run_fit.sh [--only NAME] : plan + resize, FACrunch (Unity), link. On Vengeance.
set -euo pipefail
T=$HOME/ba-native/arsenal-fit-1220; cd $T
UV="uv run -q --with texture2ddecoder --with etcpak --with numpy --with pillow python"
$UV native_fit.py plan "$@"
pgrep -f '[E]ditor/Unity .*-batchmode' >/dev/null && { echo 'Unity is running'; exit 3; }
cp tool/Editor/FACrunch.cs $HOME/ba-native/fa-native/Assets/Editor/FACrunch.cs
FA_CRUNCH_DIR=$T/out FA_CRUNCH_Q=100 timeout 14400 $HOME/Unity/Hub/Editor/6000.3.24f1/Editor/Unity -batchmode -nographics -quit -buildTarget StandaloneWindows64 -projectPath $HOME/ba-native/fa-native -executeMethod FANative.FACrunch.Run -logFile $T/unity-crunch.log || echo "unity rc=$?"
tail -1 out/crunch.log; grep -c FAILED out/crunch.log || true
$UV native_fit.py link
