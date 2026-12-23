#!/usr/bin/env bash
# test DLL for run.sh: the runtime with the version of the installed build (the game checks it), into /tmp/cmd1222
set -e; W=/home/sam/tars/work/ba-dev/replicas/codex/work; S=$W/ai-unload-1219/repo/mod/source/runtime-qa; V=${1:-0.9.15-dev.34}; T=/tmp/fa-testdll; rm -rf $T; mkdir -p $T; cp -r $W/ai-unload-1219/repo/mod $T/mod; rm -rf $T/mod/source/runtime-qa/{bin,obj}
python3 - $T/mod/source/runtime-qa/Runtime.cs $V <<'P'
import re,sys
p,v=sys.argv[1:];t=open(p).read();n,k=re.subn(r'(MelonInfo\(typeof\(FreedomArrow\.Runtime\), "Freedom Arrow", ")[^"]+(")',r'\g<1>'+v+r'\2',t);assert k==1;open(p,'w').write(n)
P
DN=$(ls -d /nix/store/*-dotnet-sdk-8.0.4*/bin | head -1); cd $T/mod/source/runtime-qa; $DN/dotnet build -c Release -p:GameDir=$W/build-inputs/game-27569374 --nologo 2>&1 | grep -E "error|Error\(s\)" | sort -u | cut -c1-220
mkdir -p /tmp/cmd1222; cp bin/Release/net6.0/FreedomArrow.Runtime.dll /tmp/cmd1222/; ls -la /tmp/cmd1222/FreedomArrow.Runtime.dll
