#!/usr/bin/env bash
# crunch.sh LIST [QUALITY]: crunch the .fat files of a crunch list (arsenal_budget.py fit --crunch-list LIST) with Unity on Vengeance and put
# them back in place. The PC must be up with Broken Arrow and Unity closed. Lateralus 20 Dec 2026: "crunch-compression for the download".
# FA_CRUNCH_WITH_GAME=1: run while Broken Arrow is open on the PC (Unity runs at the lowest priority, no window).
# The deck copies of the files are replaced only after every file came back crunched and read back with the same size and the right format.
set -euo pipefail
LIST=$1; Q=${2:-100}; R=sam@192.168.1.193; SSH="ssh -o ConnectTimeout=8 -o BatchMode=yes"; ID=crunch-$(date +%Y%m%d-%H%M%S); D=ba-native/$ID
HERE=$(cd "$(dirname "$0")" && pwd); T=$(mktemp -d /tmp/$ID.XXXX)
[ "$(cut -f1 "$LIST" | xargs -n1 basename | sort | uniq -d | wc -l)" = 0 ] || { echo "two listed files have the same name"; exit 2; }
# The PC's login shell is fish: every remote command goes through bash -s.
$SSH $R bash -s <<EOF
pgrep -f '[E]ditor/Unity .*-batchmode' >/dev/null && { echo 'Unity is running on the PC'; exit 3; }
[ "${FA_CRUNCH_WITH_GAME:-0}" = 1 ] || { pgrep -f '[B]rokenArrow.exe' >/dev/null && { echo 'Broken Arrow is running on the PC (FA_CRUNCH_WITH_GAME=1 runs anyway, at low priority)'; exit 8; }; }
mkdir -p \$HOME/$D
EOF
awk -F'\t' '{n=$1; sub(/.*\//,"",n); print n "\t" $2 "\t" $3}' "$LIST" > $T/list.txt
cut -f1 "$LIST" | tar -chf - -P -T - --transform 's|.*/||' | $SSH $R "tar -xf - -C $D"
scp -q -o BatchMode=yes $T/list.txt $R:$D/list.txt; scp -q -o BatchMode=yes "$HERE/Editor/FACrunch.cs" $R:ba-native/fa-native/Assets/Editor/FACrunch.cs
$SSH $R bash -s <<EOF
[ -s ~/ba-native/cores ] && taskset -a -pc "\$(cat ~/ba-native/cores)" \$\$ >/dev/null   # the cores this may use, as in build-sets.sh
cd ~/ba-native && FA_CRUNCH_DIR=\$HOME/$D FA_CRUNCH_Q=$Q nice -n 19 timeout 14400 \$HOME/Unity/Hub/Editor/6000.3.24f1/Editor/Unity -batchmode -nographics -quit -buildTarget StandaloneWindows64 -projectPath \$HOME/ba-native/fa-native -executeMethod FANative.FACrunch.Run -logFile \$HOME/$D/unity.log
echo unity rc=\$?; tail -1 \$HOME/$D/crunch.log; grep -c FAILED \$HOME/$D/crunch.log || true
EOF
mkdir -p $T/out; $SSH $R "cd $D && tar -cf - *.fat" | tar -xf - -C $T/out; scp -q -o BatchMode=yes $R:$D/crunch.log $T/crunch.log
python3 - "$LIST" $T/out <<'P'
import sys,struct,os,shutil
rows=[l.rstrip('\n').split('\t') for l in open(sys.argv[1]) if l.strip()];bad=[]
for p,f,_ in rows:
    b=open(os.path.join(sys.argv[2],os.path.basename(p)),'rb').read();w,h,fmt,mips,lin,n=struct.unpack('<6i',b[4:28]);ow,oh=struct.unpack('<2i',open(p,'rb').read(12)[4:])
    if b[:4]!=b'FAT1' or fmt!=int(f) or (w,h)!=(ow,oh) or len(b)!=28+n:bad.append(p)
if bad:sys.exit('NOT REPLACED, bad files: %s'%bad[:5])
a=sum(os.path.getsize(p) for p,_,_ in rows)
for p,f,_ in rows:shutil.copyfile(os.path.join(sys.argv[2],os.path.basename(p)),p+'.tmp');os.replace(p+'.tmp',p)
print('crunched in place:',len(rows),'files, %.1f -> %.1f MiB on disk'%(a/2**20,sum(os.path.getsize(p) for p,_,_ in rows)/2**20))
P
cp $T/crunch.log "$(dirname "$LIST")/$ID.log"; rm -rf $T; echo "log: $(dirname "$LIST")/$ID.log; PC folder ~/$D kept (scratch of this run)"
