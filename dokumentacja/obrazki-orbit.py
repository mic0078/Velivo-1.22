# Realistyczne obrazki planet Velivo Orbit z modeli 3D (obrazki-orbit.html, 640 punktów): przycięte, 256 x 256, z miękkim cieniem. Użycie: python obrazki-orbit.py <folder z 1.png-12.png> <folder>
import sys
from PIL import Image,ImageFilter
for i,n in enumerate(['muzyka','rozmowy','internet','kino','komputer','skroty','pliki','gry','praca','programy','dyski','zdrowie'],1):
    o=Image.open(f'{sys.argv[1]}/{i}.png').convert('RGBA');o=o.crop(o.getbbox());k=240/max(o.size);o=o.resize((round(o.width*k),round(o.height*k)),Image.LANCZOS);p=Image.new('RGBA',(256,256));p.paste(o,((256-o.width)//2,(250-o.height)//2));c=Image.new('RGBA',p.size,(4,6,18,0));c.putalpha(p.split()[3].filter(ImageFilter.GaussianBlur(4)).point(lambda v:int(v*.55)));t=Image.new('RGBA',p.size);t.paste(c,(0,4));Image.alpha_composite(t,p).save(f'{sys.argv[2]}/{n}.png',optimize=True)
