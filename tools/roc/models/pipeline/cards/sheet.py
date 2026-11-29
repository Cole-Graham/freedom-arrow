import sys
from PIL import Image,ImageDraw
ns=sys.argv[2:];c=2;r=(len(ns)+1)//2
s=Image.new('RGB',(816*c+8,(548+8)*r),(20,20,20));d=ImageDraw.Draw(s)
for i,n in enumerate(ns):
    x,y=(i%c)*824,(i//c)*556;s.paste(Image.open(f'out/{n}.png').convert('RGB'),(x,y));d.text((x+10,y+8),n.upper(),fill=(255,230,120))
s.resize((s.width//2*1,s.height//2*1)).save(sys.argv[1])
