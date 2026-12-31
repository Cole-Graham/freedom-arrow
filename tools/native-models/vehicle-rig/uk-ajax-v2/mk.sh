cd /home/sam/tars/work/ba-dev/replicas/codex/work; rm -f ajax-native/look/*.jpg; rigging-prep/.venv/bin/python ajax-native/sheet.py $1 || exit 1
/nix/store/faknn1kn5qdqdya32qz0llxpqv6732aa-blender-5.2.3/bin/blender -b -P v445/fview17.py -- ajax-native/look/job.json > ajax-native/look/job.log 2>&1; ls ajax-native/look/*.jpg | wc -l
rigging-prep/.venv/bin/python - <<'P'
from PIL import Image,ImageDraw,ImageFont
L='ajax-native/look/';R=[('0','turret 0'),('70','turret 70, gun up'),('180','turret 180'),('far','far level'),('cage','station, bar armour'),('wreck','wreck')];C=[('old',"today's Ajax v2"),('n1','N1: own rig, belt'),('n2',"N2: own rig, today's links")]
w,h=630,420;S=Image.new('RGB',(w*3,(h)*6+34),(24,24,24));d=ImageDraw.Draw(S);f=ImageFont.load_default(20)
for i,(c,cn) in enumerate(C):
    d.text((i*w+12,5),cn,fill='white',font=f)
    for j,(r,rn) in enumerate(R):S.paste(Image.open(L+f'{c}_{r}.jpg').resize((w,h)),(i*w,34+j*h));d.text((i*w+12,34+j*h+8),rn,fill=(20,20,20),font=f)
S.save('ajax-native/sheet_built.jpg',quality=90);print(S.size)
P
