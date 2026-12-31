set -o pipefail;cd /home/sam/tars/work/ba-dev/replicas/codex/work;B=/nix/store/faknn1kn5qdqdya32qz0llxpqv6732aa-blender-5.2.3/bin/blender;F='^(LAB|REP|CHK|WRK|BELT)|Error|error|line '
$B -b uk-packs-1229/fin/ares/unit.blend --python ares-native/parts.py 2>&1 | grep -E "$F" | cut -c1-600
$B -b uk-packs-1229/fin/ares/unit.blend --python ares-native/belt.py 2>&1 | grep -E "$F"
for k in battle armory;do $B -b --python ares-native/build.py -- $k 2>&1 | grep -E "$F" | cut -c1-900;done
$B -b ares-native/ares_battle.blend --python ares-native/wreck.py 2>&1 | grep -E "$F"
$B -b --python ares-native/check_fbx.py -- ares-native/fbx/*.fbx 2>&1 | grep -E "$F" > ares-native/check.txt; grep -E 'rotation|Error|line' ares-native/check.txt
echo RUNDONE
