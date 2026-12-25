# Kursory Velivo Orbit z klatek modeli 3D (kursory-orbit.html, 64 klatki po 384 punkty): arkusz 8 x 8 po 128 punktów. Nb.jpg = barwa pomnożona przez krycie, Na.jpg = krycie, Nm.png = duży podgląd do Ustawień. Użycie: python kursory-orbit.py <klatki> <folder>
import sys,numpy as np
from PIL import Image,ImageFilter
from collections import defaultdict
K,D=sys.argv[1:3];P=128
def cien(im,r,op):   # miękki ciemny brzeg: kursor widać na każdym tle
    s=Image.new('RGBA',im.size,(4,6,18,0));s.putalpha(im.split()[3].filter(ImageFilter.GaussianBlur(r)).point(lambda v:min(255,int(v*op))));return Image.alpha_composite(s,im)
for i in range(1,9):
    b=np.zeros((P*8,P*8,3),np.uint8);a=np.zeros((P*8,P*8),np.uint8);wsp=None
    for t in range(64):
        o=Image.open(f'{K}/{i}-{t:02d}.png').convert('RGBA');m=np.asarray(cien(o.resize((P,P),Image.LANCZOS),2.4,1.5),np.float32);y,x=t//8*P,t%8*P;b[y:y+P,x:x+P]=(m[...,:3]*m[...,3:]/255+.5).astype(np.uint8);a[y:y+P,x:x+P]=m[...,3]
        if t==0: cien(o.resize((192,192),Image.LANCZOS),3,1).quantize(256,method=Image.Quantize.FASTOCTREE,dither=Image.Dither.FLOYDSTEINBERG).save(f'{D}/{i}m.png',optimize=True) if i<7 else None
        s=np.asarray(o)[...,3]>150;yy,xx=np.nonzero(s);k=np.argmin(xx+yy);w=(xx[k]/384*60,yy[k]/384*60);wsp=w if wsp is None else (min(wsp[0],w[0]),min(wsp[1],w[1]),*( (max(wsp[2] if len(wsp)>2 else w[0],w[0]),max(wsp[3] if len(wsp)>3 else w[1],w[1]))))
    Image.fromarray(b).save(f'{D}/{i}b.jpg',quality=88,subsampling=0,optimize=True);Image.fromarray(a).save(f'{D}/{i}a.jpg',quality=85,optimize=True);print(i,'czubek w polu 60:',[round(float(v),2) for v in wsp])
# Ziemia do czekania: krąży wokół niej wybrany kursor
n=128;o=Image.open(sys.argv[3]).convert('RGB').resize((n,n),Image.LANCZOS);y,x=np.mgrid[0:n,0:n];x=(x+.5)/n*2-1;y=(y+.5)/n*2-1;q=x*1.13;w=y*1.13;r=np.hypot(q,w);z=np.sqrt(np.clip(1-r*r,0,1));l=np.clip(-.5*q-.55*w+.67*z,0,1)
from scipy.ndimage import map_coordinates
im=np.asarray(o,np.float32);g=np.stack([map_coordinates(im[...,c],[(w*.5+.5)*n-.5,(q*.5+.5)*n-.5],order=1,mode='nearest') for c in(0,1,2)],-1)*(l*1.25+.05)[...,None];br=np.clip(-.5*q-.55*w+.6,0,1);g=g+np.array([90,170,255])*(np.clip(r,0,1)**9*br*.8)[...,None];al=np.clip((1-r)*n/2.26+.5,0,1);po=np.exp(-np.clip(r-1,0,9)*16)*br*(r>1)*.8
A=np.maximum(al,po);C=np.where((al>0)[...,None],g,np.array([90,170,255.]));Image.fromarray(np.dstack([C.clip(0,255),A*255]).astype(np.uint8)).save(f'{D}/planeta.png',optimize=True)
