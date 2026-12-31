set -o pipefail;cd /home/sam/tars/work/ba-dev/replicas/codex/work/ajax-native;B=/nix/store/faknn1kn5qdqdya32qz0llxpqv6732aa-blender-5.2.3/bin/blender;F='^(LAB|REP|CHK|WRK|BELT)|Error|error|line '
U=../uk-packs-1229/fin/ajaxv2/unit.blend
$B -b $U --python parts.py 2>&1 | grep -E "$F" | cut -c1-300
$B -b $U --python belt.py 2>&1 | grep -E "$F"
for k in ${*:-battle links armory};do $B -b --python build.py -- $k 2>&1 | grep -E "$F" | cut -c1-1500;done
echo RUNDONE
