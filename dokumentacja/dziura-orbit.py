# Czarna dziura Velivo Orbit (velivo-orbit/dziura). Potrzebne: numpy, scipy, pillow. Użycie: python dziura-orbit.py <folder>. Tory światła w polu Schwarzschilda (promień = 1) liczone raz, tutaj; program tylko obraca wzór.
# mapa.png = który punkt dysku widać (R, G położenie na dysku od -7.3 do 7.3, B czy dysk tam jest), stale.png = cień, pierścień światła, poświata, wzor.jpg = gaz dysku w dwóch odmianach, barwy.png = od fioletu przez złoto do bieli. kosz0.png i kosz1.png (ikona pustego i pełnego kosza) zapisane raz z tego samego wzoru co dziura-orbit.hlsl
import sys,numpy as np
from scipy.ndimage import map_coordinates as mc,spline_filter,gaussian_filter,distance_transform_edt
from PIL import Image
N=768;P=7.4;Z=7.3;K=sys.argv[1]+'/'
g=(np.arange(N)+.5)/N*2-1;X,Y=np.meshgrid(g*P,g*P);ro=np.radians(-16);X,Y=X*np.cos(ro)+Y*np.sin(ro),-X*np.sin(ro)+Y*np.cos(ro)
inc=np.radians(11);e=np.array([0,-np.sin(inc),-np.cos(inc)]);gora=np.array([0,np.cos(inc),-np.sin(inc)])
x=(-e*40)[None]+X.ravel()[:,None]*np.array([1.,0,0])-Y.ravel()[:,None]*gora;v=np.repeat(e[None],x.shape[0],0);h2=(np.cross(x,v)**2).sum(1)
A=np.zeros((len(x),2));dal=np.zeros(len(x),bool);jest=np.zeros(len(x),bool);w=np.zeros(len(x),bool);zyw=np.ones(len(x),bool);minr=np.full(len(x),99.)
def a(x): return -1.5*h2[:,None]*x/((x*x).sum(1)**2.5)[:,None]
for k in range(900):
    r=np.sqrt((x*x).sum(1));dt=np.clip(.09*r,.02,1.2)[:,None]*zyw[:,None];xm=x+v*dt/2;vm=v+a(x)*dt/2;xn=x+vm*dt;vn=v+a(xm)*dt
    c=zyw&(~jest|dal)&(x[:,1]*xn[:,1]<0);t=np.where(c,x[:,1]/(x[:,1]-xn[:,1]+1e-12),0)[:,None];q=(x+(xn-x)*t)[:,[0,2]];rq=np.hypot(*q.T);d=c&(rq>1.9)&(rq<7.2)&(~dal|(rq<5.6));A[d]=q[d];dal=(d&~jest&(rq>4.7))|(dal&~d);jest|=d   # rzadki brzeg dysku nie zasłania łuku światła za nim
    x,v=xn,vn;r=np.sqrt((x*x).sum(1));minr=np.minimum(minr,r);w|=r<1.02;zyw=~w&~((r>42)&((x*v).sum(1)>0))
    if not zyw.any(): break
A=A.reshape(N,N,2);jest=jest.reshape(N,N);w=w.reshape(N,N);minr=minr.reshape(N,N)
i=distance_transform_edt(~jest,return_distances=False,return_indices=True);A=A[i[0],i[1]]
def maly(q): return q.reshape(N//2,2,N//2,2).mean((1,3))
def zapisz(n,*k): Image.fromarray((np.clip(np.dstack(k),0,1)*255+.5).astype('u1')).save(K+n)
# tam, gdzie obok siebie leżą dwa różne kawałki dysku, krycie łagodnie zanika - bez ząbków
szew=np.zeros((N,N),bool)
for o in (0,1): s_=np.abs(np.diff(A,axis=o)).max(-1)>.7;szew|=np.pad(s_,((1,0),(0,0)) if o==0 else ((0,0),(1,0)))|np.pad(s_,((0,1),(0,0)) if o==0 else ((0,0),(0,1)))
kry=np.clip(gaussian_filter((jest&~szew).astype(float),1.6)*2-1,0,1)
zapisz('mapa.png',A[::2,::2,0]/Z/2+.5,A[::2,::2,1]/Z/2+.5,maly(kry))
r=np.hypot(A[...,0],A[...,1]);lum=jest*np.clip((r-2.25)/.45,0,1)*np.clip((5.6-r)/2,0,1)*(3.1/r);pos=gaussian_filter(lum,16)*.55+gaussian_filter(lum,43)*.6;m=np.clip((1-np.hypot(*np.meshgrid(g,g)))*6,0,1)
zapisz('stale.png',maly(gaussian_filter(w.astype(float),1)),maly(np.exp(-((minr-1.62)/.09)**2)*~w),maly(pos*m/pos.max()))
rng=np.random.default_rng(5);AA,B=1024,256
def szum(fa,fb,o,gg):
    s=0;am=1;n=0;yy,xx=np.mgrid[0:B,0:AA]
    for j in range(o): ka,kb=fa*2**j,fb*2**j;t=spline_filter(rng.standard_normal((kb+4,ka)),order=3,mode='grid-wrap');s=s+am*mc(t,[yy/B*kb+2,xx/AA*ka],order=3,mode='grid-wrap',prefilter=False);n+=am;am*=gg
    s=s/n;l,h=np.percentile(s,[2,98]);return np.clip((s-l)/(h-l),0,1)
M=640;gx=((np.arange(M)+.5)/M*2-1)*Z;xx,yy=np.meshgrid(gx,gx);rr=np.hypot(xx,yy);f=np.arctan2(yy,xx)
def dysk(z,s): return mc(z,[np.clip((rr-1.9)/5.4,0,1)*(B-1),((f+s*np.log(np.maximum(rr,1)))/2/np.pi%1)*AA],order=1,mode='grid-wrap')
n1,n2=dysk(szum(5,8,5,.66),3.2),dysk(szum(7,11,4,.6),2.2);Image.fromarray((np.dstack([n1,n2,n1*0])*255).astype('u1')).save(K+'wzor.jpg',quality=90,subsampling=0)
k=np.array([[0,.02,.0,.05],[.22,.30,.06,.42],[.45,.92,.32,.22],[.7,1,.68,.26],[1,1,.95,.80],[1.6,1,1,1]]);h=np.linspace(0,1.6,256);l=np.stack([np.interp(h,k[:,0],k[:,j]) for j in(1,2,3)],-1);Image.fromarray((np.repeat(l[None],4,0)*255).astype('u1')).save(K+'barwy.png')
