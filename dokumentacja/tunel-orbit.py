# Tekstury skoku przez tunel Velivo Orbit (velivo-orbit/tunel). Potrzebne: numpy, scipy, pillow. Użycie: python tunel-orbit.py <folder>. Smugi i siatka: w poziomie kąt dookoła (zakładka 32 punkty z obu stron), w pionie głębia; rdzeń: widok wprost
import sys,numpy as np
from PIL import Image
from scipy.ndimage import gaussian_filter
D=sys.argv[1];W,H=1984,1024;g=np.random.default_rng(12);u=(np.arange(W)+.5)/W;v=(np.arange(H)+.5)/H
def zapis(n,o): o=np.pad((np.clip(o,0,1)*255+.5).astype(np.uint8),((0,0),(32,32),(0,0)),mode='wrap');Image.fromarray(o).save(f'{D}/{n}.jpg',quality=90,subsampling=0)
def okr(a,b): d=np.abs(a-b);return np.minimum(d,1-d)
# smugi: jasna głowa z przodu, ogon gaśnie w głąb
o=np.zeros((H,W,3),np.float32)
for i in range(30):
    c=(i+g.uniform(.15,.85))/30;s=g.uniform(.0016,.0090)*(1 if g.random()<.75 else 1.9);l=g.uniform(.35,.85);t=((v-g.random())%1)/l;pr=np.clip(t/.05,0,1)*np.clip(1-t,0,1)**1.7*(t<1);k=np.array([.02,.16,1.])*(1-(q:=g.random()))+np.array([.05,.62,1.])*q;d=okr(u,c)/s
    o+=(pr[:,None]*np.exp(-d*d))[...,None]*k*.62+(pr[:,None]*np.exp(-d*d*11))[...,None]*np.array([.6,.92,1.])*.55
for i in range(22):
    c,y=g.random(),g.random();s=g.uniform(.0020,.0034);d=(okr(u,c)/s)[None]**2+(okr(v,y)/(s*1.5))[:,None]**2;k=np.array([(1.,.26,.36),(1.,.84,.14),(.42,.9,1.)][i%3]);o+=np.exp(-d*.45)[...,None]*k*1.1+np.exp(-d*2.6)[...,None]*.9
zapis('smugi',1-np.exp(-o*1.15))
# siatka: linie wzdłuż i pierścienie; wystarczy połowa wysokości
H=512;v=(np.arange(H)+.5)/H
a=np.abs((u*14)%1-.5)/14;b=np.abs((v*8)%1-.5)/8;L=np.exp(-(a/.00085)**2)*.85+np.exp(-(a/.0030)**2)*.22;P=np.exp(-(b/.0042)**2)*.95+np.exp(-(b/.013)**2)*.22;m=np.maximum(L[None],P[:,None]);zapis('siatka',m[...,None]*np.array([.30,.13,1.])*.85+(P[:,None]**3*np.ones((1,W)))[...,None]*np.array([.06,.10,.12]))
# rdzeń: splątane, świecące nitki i blask
n=640;y,x=np.mgrid[0:n,0:n];x=(x+.5)/n*2-1;y=(y+.5)/n*2-1;r=np.hypot(x,y)*.555;o=np.zeros((n,n),np.float32)
for i in range(34):
    f=g.uniform(0,6.28);k=g.uniform(-.9,.9);z=g.uniform(.05,.19);t=np.linspace(0,1,420);w=gaussian_filter(np.cumsum(g.normal(size=420)),14);w=(w-w[0])/(np.ptp(w)+1e-3);R=z*t**.8;A=f+k*3*t+w*.9;px=((R*np.cos(A))/.555*.5+.5)*n;py=((R*np.sin(A))/.555*.5+.5)*n;j=np.zeros((n,n),np.float32);np.add.at(j,(py.astype(int),px.astype(int)),(1-t)**.6);o+=gaussian_filter(j,1.0)*1.7+gaussian_filter(j,4)*2.6
c=1-np.exp(-(o[...,None]*np.array([.80,.32,1.])*1.1+np.exp(-(r/.115)**2)[...,None]*np.array([.36,.13,1.])*.9+np.exp(-(r/.028)**2)[...,None]*np.array([1.,.72,1.])*1.3));c*=np.clip((.5-r)/.2,0,1)[...,None];Image.fromarray((np.clip(c,0,1)*255+.5).astype(np.uint8)).save(f'{D}/rdzen.jpg',quality=92,subsampling=0)
