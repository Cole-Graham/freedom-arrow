"""@Dust / @Mosaic colour sheets for the Cheetah 105 (Shawn1989 9 Dec 15:2x: "Add 3 paint scheme in the folder as options"), at each default
sheet's converted size (LANCZOS, as famconv). Arsenal CM-34 parts share the CM-34's own @Dust/@Mosaic files; battle keeps 1024 copies."""
from PIL import Image
T='src/textures/';B='bake/';C='base_tex/'
SRC={'tex0':{'Dust':T+'m_cm105_d2_barrel@Dust.png','Mosaic':T+'m_cm105_d2_barrel@Mosaic.png'},
     'tex1':{'Dust':T+'m_cm105_d2_hull17@Dust.png','Mosaic':T+'m_cm105_d2_hull17@Mosaic.png'},
     'tex2':{'Dust':B+'D2_V24_Barrel_Dust.png','Mosaic':T+'D2_V24_Barrel_Mosaic.png'},
     'tex9':{'Dust':T+'D2_Turret_Armor_Dust.png','Mosaic':T+'D2_Turret_Armor_Mosaic.png'},
     'tex12':{'Dust':B+'D2_V24_Hull_Dust.png','Mosaic':T+'D2_V24_Hull_Mosaic.png'},
     'tex11':{'Dust':C+'cm34_tex0@Dust.png','Mosaic':C+'cm34_tex0@Mosaic.png'},
     'tex10':{'Dust':C+'cm34_tex1@Dust.png','Mosaic':C+'cm34_tex1@Mosaic.png'},
     'tex6':{'Dust':C+'cm34_tex2@Dust.png','Mosaic':C+'cm34_tex2@Mosaic.png'}}
n=0
for stem in ('m_roc_cheetah105_static','m_roc_cheetah105_lo_static'):
    for t,sc in SRC.items():
        try:base=Image.open(f'models/{stem}_{t}.png')
        except FileNotFoundError:continue   # Arsenal CM-34 parts use the shared CM-34 files
        for s,f in sc.items():
            Image.open(f).convert('RGBA').resize(base.size,Image.LANCZOS).save(f'models/{stem}_{t}@{s}.png');n+=1
print('scheme sheets',n)
