cd /home/sam/tars/work/ba-dev/replicas/codex/work/ajax-native;B=/nix/store/faknn1kn5qdqdya32qz0llxpqv6732aa-blender-5.2.3/bin/blender
while [ ! -f ajax_armory.blend ];do sleep 2;done
$B -b ajax_battle.blend --python wreck.py 2>&1 | grep -E '^WRK|Error|line '
$B -b --python check_fbx.py -- fbx/*.fbx 2>&1 | grep -E '^CHK|Error|line ' > check.txt; grep -E 'rotation|meshes|Error|line' check.txt | cut -c1-420
p(){ $B -b $1.blend --python pose.py -- $PWD/$2.png $3 > /tmp/p_$2.log 2>&1 || true;grep -E 'Error|line ' /tmp/p_$2.log;}
p ajax_battle p_n1 "40 12 1.0 rest";p ajax_battle p_n1move "40 12 1.0 move cage";p ajax_battle p_n1rws "140 18 1.0 move rws"
p ajax_links p_n2 "40 12 1.0 rest";p ajax_battle p_n1far "40 12 1.0 rest LOD2";p ajax_wreck p_wreck "45 16 1.0 rest";p ajax_armory p_arm "40 12 1.0 move"
echo PICSDONE
