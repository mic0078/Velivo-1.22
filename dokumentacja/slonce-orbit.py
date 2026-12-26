# Słońce Velivo Orbit (velivo-orbit/kule). Potrzebne: numpy, scipy, pillow. Użycie: python slonce-orbit.py <folder>. 7p.jpg = powierzchnia dookoła gwiazdy (R plamy, G i B żyłki), 7o.jpg = płytka płomieni bez szwu (R języki, G kłęby); brzegi powtórzone, żeby łączenie było gładkie.
# 7m.png (mały podgląd do menu) zapisany raz z tego samego wzoru co slonce-orbit.hlsl i slonce-korona-orbit.hlsl
import sys,numpy as np
from scipy.ndimage import map_coordinates as mc, spline_filter
from PIL import Image
rng=np.random.default_rng(7); N=96
V=[spline_filter(rng.standard_normal((N,N,N)),order=3,mode='grid-wrap') for _ in range(4)]
def szum(v,p,f): 
    r=mc(V[v],[(c*f+17.3*(i+1)+f)%N for i,c in enumerate(p)],order=3,mode='grid-wrap',prefilter=False); return r*.95
def fbm(v,p,f,o,g=.55):
    s=0;a=1;n=0
    for i in range(o): s=s+a*szum((v+i)%4,p,f*2.03**i);n+=a*a;a*=g
    return s/np.sqrt(n)
def zyly(v,p,f,o,g=.6):
    s=0;a=1;n=0
    for i in range(o): s=s+a*np.exp(-np.abs(szum((v+i)%4,p,f*2.03**i))*2.6);n+=a;a*=g
    return s/n
def norm(x,a=1,b=99):
    l,h=np.percentile(x,[a,b]);return np.clip((x-l)/(h-l),0,1)
W,H=1984,992
lon=np.linspace(0,2*np.pi,W,endpoint=False)[None];y=np.linspace(-1,1,H)[:,None];c=np.sqrt(np.maximum(0,1-y*y))
P=[c*np.cos(lon),y+0*lon,c*np.sin(lon)]
w=[fbm(i,P,3.5,4)*.10 for i in range(3)]; Q=[a+b for a,b in zip(P,w)]
w2=[fbm(i+1,P,11,3)*.035 for i in range(3)]; Q2=[a+b for a,b in zip(Q,w2)]
R=norm(fbm(0,Q2,2.3,6,.72))
G=norm(zyly(1,Q2,9,4)*(.75+.25*norm(fbm(2,P,6,3))),2,99.7)
B=norm(zyly(3,Q2,7,4)*(.75+.25*norm(fbm(1,P,5,3))),2,99.7)
def zapisz(t,n,g,b): Image.fromarray((np.pad(t,((b,b),(g,g),(0,0)),mode='wrap')*255).astype('u1')).save(sys.argv[1]+'/'+n,quality=90,subsampling=0)
zapisz(np.dstack([R,G,B]),'7p.jpg',32,0)
# płomienie: płytka bez szwu (torus w 4D zastąpiony okresowym szumem 2D)
M=992
def per(seed,f,o,g=.55,z=False):
    r=np.random.default_rng(seed);yy,xx=np.mgrid[0:M,0:M]/M;s=0;a=1;n=0
    for i in range(o):
        k=f*2**i;t=spline_filter(r.standard_normal((k,k)),order=3,mode='grid-wrap');sz=mc(t,[(yy+WY)*k%k,(xx+WX)*k%k],order=3,mode='grid-wrap',prefilter=False)
        s=s+a*(np.exp(-np.abs(sz)*2.4) if z else sz);n+=a;a*=g
    return s/n
WX=WY=0;wx,wy=per(1,5,4),per(2,5,4);WX,WY=wx*.05,wy*.05;wx,wy=per(3,14,3),per(4,14,3);WX,WY=WX+wx*.016,WY+wy*.016
R=norm(per(5,7,6,.62,True)*(.6+.4*norm(per(6,5,3))),2,99.6);G=norm(per(7,5,5,.6))
zapisz(np.dstack([R,G,G*0]),'7o.jpg',16,16)
