#!/usr/bin/env bash
# the rules of the general's picture of the enemy, his jobs for a group that can move nothing (jobs-test), and the class rule of the game against tools/ai-general/classes.py for every unit. usage: picture-test.sh TABLES_DIR; exit code 1 when something fails
set -e; cd "$(dirname "$0")"; DN=$(ls -d /nix/store/*-dotnet-sdk-8.0.4*/bin | head -1); SP=$(find ../../mod/source -name spaag-weapons.json | head -1); "$DN/dotnet" build -c Release --nologo -v q >/dev/null || { "$DN/dotnet" build -c Release --nologo | grep -E "error" | sort -u; exit 1; }
X="$DN/dotnet bin/Release/net8.0/ai-sim.dll $1 $SP"; $X picture-test; $X jobs-test; C=$(mktemp); $X classes | grep -E "^[0-9]+ " > "$C"; python3 ../ai-general/classes.py --check "$C"
