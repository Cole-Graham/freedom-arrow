#!/usr/bin/env bash
# test DLL for run.sh: the runtime with the version of the installed build (the game checks it), into /tmp/llm1222
set -e; W=/home/sam/tars/work/ba-dev/replicas/codex/work; python3 $W/llm-general-wt/tools/ai-general/check_code.py; S=$W/llm-general-wt/mod/source/runtime-qa; V=${1:-$(ssh sam@192.168.1.193 "python3 -c 'import json,os;print(json.load(open(os.path.expanduser(\"~/.local/share/Steam/steamapps/common/broken_arrow/UserData/FreedomArrow/payload-manifest.json\")))[\"version\"])'")}; [ -n "$V" ]; T=/tmp/fa-testdll-llm; rm -rf $T; mkdir -p $T; cp -r $W/llm-general-wt/mod $T/mod; rm -rf $T/mod/source/runtime-qa/{bin,obj}
# which code this is: the commit, and dirty=1 when the source has changes that are not committed. The log of the match prints it (FA_BUILD), run.sh stops on dirty=1
G="git -C $W/llm-general-wt"; STAMP="commit=$($G rev-parse --short=8 HEAD) dirty=$([ -z "$($G status --porcelain -- mod/source)" ] && echo 0 || echo 1) version=$V"
python3 - $T/mod/source/runtime-qa/Runtime.cs $V "$STAMP" <<'P'
import re,sys
p,v=sys.argv[1:3];t=open(p).read();n,k=re.subn(r'BuildCommit=""',f'BuildCommit="{sys.argv[3]}"',t);assert k==1;t=n;n,k=re.subn(r'(MelonInfo\(typeof\(FreedomArrow\.Runtime\), "Freedom Arrow", ")[^"]+(")',r'\g<1>'+v+r'\2',t);assert k==1;open(p,'w').write(n)
P
DN=$(ls -d /nix/store/*-dotnet-sdk-8.0.4*/bin | head -1); cd $T/mod/source/runtime-qa; $DN/dotnet build -c Release -p:GameDir=$W/build-inputs/game-27569374 --nologo 2>&1 | grep -E "error|Error\(s\)" | sort -u | cut -c1-220
mkdir -p /tmp/llm1222; echo "$STAMP" | tee /tmp/llm1222/build.txt; cp bin/Release/net6.0/FreedomArrow.Runtime.dll /tmp/llm1222/; ls -la /tmp/llm1222/FreedomArrow.Runtime.dll
