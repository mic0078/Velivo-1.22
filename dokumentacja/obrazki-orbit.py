# Zestaw realistyczny obrazków Velivo Orbit z modeli 3D (obrazki-orbit.html: dwanaście planet; zestaw-orbit.html: reszta, z rysunków Rysunki.cs i modele dysków, folderów, kosza i symboli paneli). Użycie: python obrazki-orbit.py <folder z 1.png-12.png> <folder z resztą> <folder programu>
import sys,glob,os
import numpy as np
from PIL import Image,ImageFilter
A,B,D=sys.argv[1:4];Z={'+':'plus','-':'minus'}
def cien(o,n,pole,r,sila,dy):
    o=o.crop(o.getbbox());k=pole/max(o.size);o=o.resize((max(1,round(o.width*k)),max(1,round(o.height*k))),Image.LANCZOS);p=Image.new('RGBA',(n,n));p.paste(o,((n-o.width)//2,(n-2*dy-o.height)//2+dy//2));c=Image.new('RGBA',p.size,(4,6,18,0));c.putalpha(p.split()[3].filter(ImageFilter.GaussianBlur(r)).point(lambda v:int(v*sila)));t=Image.new('RGBA',p.size);t.paste(c,(0,dy));return Image.alpha_composite(t,p)
for i,n in enumerate(['muzyka','rozmowy','internet','kino','komputer','skroty','pliki','gry','praca','programy','dyski','zdrowie'],1): cien(Image.open(f'{A}/{i}.png').convert('RGBA'),256,240,4,.55,3).save(f'{D}/{n}.png',optimize=True)
for f in sorted(glob.glob(B+'/*.png')):
    n=os.path.basename(f)[:-4]
    if n[:2]=='t-' or os.path.exists(f'{D}/{n}.png') and n in('muzyka','rozmowy','internet','kino','komputer','skroty','pliki','gry','praca','programy','dyski','zdrowie'): continue
    o=Image.open(f).convert('RGBA')
    if n[:2]=='s-':   # symbol panelu: sama jasność i krycie, barwę nadaje program; położenie w polu zostaje
        o=o.crop(o.getbbox());k=88/max(o.size);o=o.resize((max(1,round(o.width*k)),max(1,round(o.height*k))),Image.LANCZOS);p=Image.new('RGBA',(96,96));p.paste(o,((96-o.width)//2,(96-o.height)//2));a=np.asarray(p,np.float32);l=a[...,:3].mean(-1);v=l[a[...,3]>128];l=np.clip((l-np.percentile(v,2))/(np.percentile(v,98)-np.percentile(v,2)),0,1)*200+55;Image.fromarray(np.dstack([l,a[...,3]]).astype(np.uint8),'LA').save(f'{D}/{n}.png',optimize=True);continue
    w=cien(o,192,180,3,.5,2)
    if n[:4]=='dysk' or n[:8] in('folder-0','folder-1'): b=w.getbbox();w=w.crop((0,b[1],192,b[3]))   # szerszy niż wyższy: na kuli dostaje więcej miejsca
    w.quantize(256,method=Image.Quantize.FASTOCTREE,dither=Image.Dither.FLOYDSTEINBERG).save(f'{D}/{Z.get(n,n)}.png',optimize=True)
