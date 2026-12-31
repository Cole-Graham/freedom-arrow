# pc.sh RUN: one Unity run of the vehicle set UKV on Sam's PC (Virgil V627-5, V628-5): cores 16-31, idle priority, 15 minutes at most here and there. Nothing of the other sets, the game or the screen is touched.
set -u; T=/home/sam/tars/work/ba-dev/replicas/codex/work/ajax-native; PC=sam@192.168.1.193; RUN=$1; echo "START $(date +%T) $RUN"
ssh -o ConnectTimeout=8 $PC bash -s <<'P' || exit 1
a=$(awk '$3=="nvme0n1"{print $13}' /proc/diskstats); sleep 3; b=$(awk '$3=="nvme0n1"{print $13}' /proc/diskstats); u=$(( (b-a)/30 )); echo "disk busy $u %, $(free -g | awk '/Mem/{print $7}') GB free, game $(pgrep -f '[B]rokenArrow.exe' >/dev/null && echo runs || echo 'not running')"
pgrep -f '[E]ditor/Unity .*-batchmode' >/dev/null && { echo "STOP: a Unity build runs"; exit 1; }; [ "$(cat ba-native/cores)" = 16-31 ] && [ $u -lt 60 ]
P
ssh $PC "mkdir -p ba-native/ukv/$RUN"; rsync -a $T/$RUN/ $PC:ba-native/ukv/$RUN/ && timeout 960 ssh -o ServerAliveInterval=30 $PC bash -s $RUN ${2:-} <<'P'
set -eu; RUN=$1; N=$HOME/ba-native; R=$N/ukv/$RUN; mkdir -p $N/in/ukv $N/fa-native/Assets/FAVehicles $N/ukv/backup-$RUN
cp -n $N/fa-native/Assets/Editor/BuildRocNative.cs $N/ukv/backup-$RUN/; cp $R/*.cs $N/fa-native/Assets/Editor/; cp $R/in/* $N/in/ukv/; cp -r $R/veh/. $N/fa-native/Assets/FAVehicles/; cp $R/ukv-config.json $N/
for f in tex0.fat tex0_n.fat tex0_mask.fat; do cp -L $N/in/usru2/m_ajaxv2_lo_static_$f $N/in/ukv/; done; cp -L $N/in/usru2/m_ajaxv2_lo_static.matflat.json $N/in/ukv/; cp -L $N/in/usru2/m_ajaxv2_static_tex[012]*.fat $N/in/usru2/m_ajaxv2_static.matflat.json $N/in/ukv/
cd $N; FA_UNITY_LIMIT=840 timeout 900 ionice -c3 nice -n 19 bash build-sets.sh --config dev UKV 2>&1 | tail -5; if [ -n "${2:-}" ]; then taskset -a -pc 16-31 $$ >/dev/null; cd $N/fa-native; FA_SET=UKV FA_VEHICLE=$2 FA_PACKAGE=$R/$(basename $2).unitypackage timeout 300 ionice -c3 nice -n 19 $HOME/Unity/Hub/Editor/6000.3.24f1/Editor/Unity -batchmode -nographics -quit -projectPath . -executeMethod FANative.BuildVehicle.Export -logFile $N/ukv/$RUN/export.log; ls -la $R/*.unitypackage; grep -c 'FAVEHICLE package' $N/ukv/$RUN/export.log; cd $N; fi; grep -E "error CS|Exception:|FANATIVE build error|FAVEHICLE" build-sets-dev-ukv.log | grep -v ' link ' | sort -u | cut -c1-260 | head -60
P
echo "rc $?"; mkdir -p $T/pull-$RUN; rsync -a $PC:ba-native/fa-native/ServerData/FA_UKV/ $T/pull-$RUN/; rsync -a $PC:ba-native/build-sets-dev-ukv.log $T/pull-$RUN/; ls -la $T/pull-$RUN | awk '{print $5,$9}'; [ -n "${2:-}" ] && rsync -a $PC:ba-native/ukv/$RUN/*.unitypackage $T/; echo "END $(date +%T)"
