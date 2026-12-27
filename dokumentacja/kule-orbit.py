# Kule centralne Velivo Orbit (velivo-orbit/kule). Potrzebne: numpy, scipy, pillow. Użycie: python kule-orbit.py <folder> [numery]. Nm.png = mały podgląd do menu i 2o.png = stałe odblaski szkła: zapisane raz z tego samego wzoru co kula-orbit.hlsl. Trzy obrazy na kulę:
# Np.jpg = barwa powierzchni dookoła (w pionie równe pola, więc wiersz to wprost wysokość na kuli), Nr.png = nachylenie w prawo i w dół oraz cień zagłębień (do połowy) albo własne świecenie (od połowy), Ns.png = światło: barwa dla każdego kierunku powierzchni
import sys,numpy as np
from PIL import Image
from scipy.ndimage import map_coordinates,gaussian_filter
K=1.5;W,H=int(2048*K),int(652*K);SW,SH=W*2,H*2;Z_=W//64    # K: ile razy gęściej niż pierwsze obrazy 2048x652 (właściciel 2026-12-27: poszarpane krawędzie płytek); rozmycia liczone są w punktach tamtych
Y,X=np.mgrid[0:SH,0:SW].astype(np.float32);lon=(X+.5)/SW*2*np.pi-np.pi;y=(Y+.5)/SH*2-1;c=np.sqrt(1-y*y);P=(c*np.sin(lon),y,c*np.cos(lon))
def gl(v,a,b): t=np.clip((v-a)/(b-a),0,1);return t*t*(3-2*t)
def hx(h): return np.array([int(h[i:i+2],16) for i in(1,3,5)],np.float32)/255
def paleta(v,*ks): ps=np.array([k[0] for k in ks]);k_=np.array([hx(k[1]) for k in ks]);return np.stack([np.interp(v,ps,k_[:,i]) for i in range(3)],-1)
def obr(p,a):
    x,y,z=p;a=np.radians(a);return x*np.cos(a)-y*np.sin(a),x*np.sin(a)+y*np.cos(a),z
def szum(seed,p,baza=3,okt=6,g=.52):
    r=np.random.default_rng(seed);o=0;s=0;a=1
    for k in range(okt):
        f=baza*2**k;n=min(64,f*3+4);q=[(v+1.3)*f for v in p];o=o+a*map_coordinates(r.random((n,n,n)).astype(np.float32),[v.ravel() for v in q],order=1,mode='grid-wrap').reshape(SH,SW);s+=a;a*=g
    o=o/s;return (o-o.mean())/o.std()
def roz(v,s): return gaussian_filter(v,s*K,mode=('nearest','wrap'))
def kratery(p,seed,ile,rmin,rmax):
    r=np.random.default_rng(seed);h=np.zeros((SH,SW),np.float32)
    for R in sorted(rmin*(rmax/rmin)**(r.random(ile)**2.6),reverse=True):   # młodszy, mniejszy krater zaciera starszy
        v=r.normal(size=3);v/=np.linalg.norm(v);a=p[1];m=np.abs(np.arcsin(np.clip(P[1][:,0],-1,1))-np.arcsin(v[1]))<R*3.2;i=np.where(m)[0];s=slice(i[0],i[-1]+1);d=np.arccos(np.clip(P[0][s]*v[0]+P[1][s]*v[1]+P[2][s]*v[2],-1,1))/R
        w=1-gl(d,.9,1.25);h[s]=h[s]*(1-w)+R*(np.where(d<1,(np.clip(d,.45,1)**2-1)*.8,0)+np.exp(-((d-1.02)/.13)**2)*.45)
    return h
def komorki(p,sr):   # najbliższy i drugi środek
    d0=np.full((SH,SW),-9.,np.float32);d1=d0.copy();kt=np.zeros((SH,SW),np.int32)
    for i,v in enumerate(sr):
        a=np.arcsin(np.clip(v[1],-1,1));m=np.abs(np.arcsin(P[1][:,0])-a)<.75;j=np.where(m)[0];s=slice(j[0],j[-1]+1);e=p[0][s]*v[0]+p[1][s]*v[1]+p[2][s]*v[2];b=e>d0[s];d1[s]=np.where(b,d0[s],np.maximum(d1[s],e));kt[s]=np.where(b,i,kt[s]);d0[s]=np.where(b,e,d0[s])
    a0,a1=np.arccos(np.clip(d0,-1,1)),np.arccos(np.clip(d1,-1,1));return a1-a0,kt
def spirala(n,g=None,r=0):
    k=np.arange(n);z=1-2*(k+.5)/n;f=k*2.399963;s=np.stack([np.sqrt(1-z*z)*np.cos(f),z,np.sqrt(1-z*z)*np.sin(f)],1);s=s+(g.normal(size=s.shape)*r if g is not None else 0);return s/np.linalg.norm(s,axis=1,keepdims=True)
def geodezyjna(f):   # punkty na dwudziestościanie: komórki wokół nich to sześciokąty (i dwanaście pięciokątów)
    t=(1+5**.5)/2;V=np.array([(-1,t,0),(1,t,0),(-1,-t,0),(1,-t,0),(0,-1,t),(0,1,t),(0,-1,-t),(0,1,-t),(t,0,-1),(t,0,1),(-t,0,-1),(-t,0,1)],float);T=[(a,b,c) for a in range(12) for b in range(a+1,12) for c in range(b+1,12) if max(np.linalg.norm(V[a]-V[b]),np.linalg.norm(V[b]-V[c]),np.linalg.norm(V[a]-V[c]))<2.1]
    s=[(V[a]*i+V[b]*j+V[c]*(f-i-j)) for a,b,c in T for i in range(f+1) for j in range(f+1-i)];s=np.array(s);s/=np.linalg.norm(s,axis=1,keepdims=True);return np.unique(s.round(6),axis=0)
SK=.0367*1.3
def nach(h,s=1.5):
    h=roz(h,s/K*1.2);dl=(np.roll(h,-1,1)-np.roll(h,1,1))/2*SW/(2*np.pi)/np.maximum(c,.12);dy=np.gradient(h,axis=0)*SH/2*c;return dl*SK,dy*SK
def swiatlo(*ls,tlo='#000000',tm=0,bl=()):
    n=256;yy,xx=np.mgrid[0:n,0:n];x=(xx+.5)/n*2-1;y=(yy+.5)/n*2-1;r=np.maximum(np.hypot(x,y),1e-6);k=np.minimum(1,.999/r);x,y=x*k,y*k;z=np.sqrt(np.clip(1-x*x-y*y,0,1));N=np.stack([x,y,z],-1);o=hx(tlo)*tm*np.ones((n,n,3))
    for (l,b,m,os,*mk) in ls:
        l=np.array(l,float);l/=np.linalg.norm(l);d=np.clip(N@l,0,1)**os*m
        if mk: d=d*gl(x*mk[0],mk[1],mk[2])
        o=o+d[...,None]*hx(b)
    for (l,b,m,os) in bl:
        l=np.array(l,float);l/=np.linalg.norm(l);h=l+[0,0,1];h/=np.linalg.norm(h);o=o+(np.clip(N@h,0,1)**os*m)[...,None]*hx(b)
    return 1-np.exp(-o*1.25)
def zapis(i,barwa,h,cien,swieci,sw,s=1.5,nn=None):
    gx,gy=nn if nn else nach(h,s);zak=lambda o:Image.fromarray(np.pad(np.asarray(o),((0,0),(Z_,Z_),(0,0)),mode='wrap'))   # zakładka z obu stron: na złączeniu nie widać szwu
    ob=lambda a,m='RGB':Image.fromarray((np.clip(a,0,1)*255+.5).astype(np.uint8)).resize((W-2*Z_,H),Image.BOX)
    k=np.broadcast_to(np.asarray(barwa,np.float32),(SH,SW,3));zak(ob(k)).save(f'{D}/{i}p.jpg',quality=88)
    b=np.where(swieci>.004,.5+.5*np.clip(swieci,0,1),.5*np.clip(cien,0,1));zak(ob(np.dstack([gx/3+.50196,gy/3+.50196,b]))).save(f'{D}/{i}r.jpg',quality=92,subsampling=0)
    Image.fromarray((sw*255+.5).astype(np.uint8)).save(f'{D}/{i}s.png',optimize=True)
def wn(h,s,m): return np.clip(1+(h-roz(h,s))*m,.12,1)
D=sys.argv[1];co=sys.argv[2:] or list('123456');Z=np.zeros((SH,SW),np.float32)
if '1' in co:   # Neonowy Księżyc
    h=kratery(P,17,900,.018,.34);h=h*.9+szum(3,P,3,7)*.003+np.exp(-(np.abs(szum(4,P,1,5))/.07)**2)*.02
    zapis(1,[1,1,1],h,wn(h,14,20),Z,swiatlo(((-.95,-.35,.12),'#ff1478',1.9,1.4),((-.45,.95,-.05),'#ff6a08',2.4,1.5,-1,-.35,.15),((.8,-.55,.18),'#8a22f0',1.7,1.3),((.6,.85,-.12),'#0a4cff',2.6,1.6,1,-.1,.4),((0,0,1),'#5a1a90',.28,1),bl=(((-.7,-.7,.35),'#ffb0e8',.3,40),)))
if '2' in co:   # Szklana mgławica
    a=szum(5,P,2,7,.55);b=szum(6,P,2,6);q=szum(7,tuple(P[k]+a*.06 for k in(0,1,2)),3,6);m1=gl(a,-.4,2);m2=gl(b,-.2,2);zy=np.exp(-(q/.16)**2);im=hx('#0b0a2a')*.45+m1[...,None]*hx('#7a3cff')*1.0+m2[...,None]*hx('#12c8c0')*.8+(zy*m1)[...,None]*hx('#ff8ad8')*.6
    g=np.random.default_rng(8);gw=np.zeros((SH,SW),np.float32);n=2600;gw[(g.integers(0,1304,n)*K).astype(int),(g.integers(0,4096,n)*K).astype(int)]=g.random(n)**4*60*K*K;im=1-np.exp(-(im+roz(gw,1.5)[...,None]*4)*1.25);zapis(2,im,Z,Z+1,Z+1,swiatlo(((0,0,1),'#000000',0,1)))
if '3' in co:   # Reaktor: sześciokątne płyty jak w kuli geodezyjnej, światło w szczelinach
    sr=geodezyjna(8);m,kt=komorki(P,sr);sz=1-gl(m,.010,.024);g=np.random.default_rng(6);wys=(g.random(len(sr))[kt]*.05+gl(m,.02,.07)*.016)*(1-sz)-sz*.03;poz=np.clip(.62+.35*szum(9,P,1,4),.15,1);bar=paleta(P[0]*.6+P[1]*.5,(-.9,'#22f0d0'),(0,'#4f8cff'),(.9,'#ff4fd0'));z_=np.clip(sz*poz+roz(sz*poz,9)*.35,0,1)
    zapis(3,hx('#6a70d8')*(1-z_[...,None])+bar*z_[...,None],wys,wn(wys,12,22),np.where(z_>.02,z_,0),swiatlo(((-.6,-.75,.5),'#8a94ff',1.0,1),((.85,.5,.15),'#b050ff',1.3,1.2),((0,0,1),'#303a80',.35,1),bl=(((-.5,-.7,.6),'#dfe8ff',.7,36),)))
if '4' in co:   # Żar pod skorupą
    g=np.random.default_rng(5);wa=[roz(szum(24+k,P,3,4),3)*.036 for k in(0,1,2)];p=[P[k]+wa[k] for k in(0,1,2)];d=np.sqrt(sum(v*v for v in p));p=[v/d for v in p];m,kt=komorki(p,spirala(150,g,.10));pl=gl(m,.010,.045);n1=szum(21,P,5,6);h=pl*(.04+.04*g.random(150)[kt])+n1*.0035*pl;sz=1-pl;z_=np.clip(sz**1.4*1.1+roz(sz,12)*.30,0,1)
    zapis(4,hx('#8a7ab8')*(1-z_[...,None])*(.8+.1*n1[...,None])+paleta(z_,(0,'#ff2a04'),(.5,'#ff6a14'),(1,'#ffc850'))*z_[...,None],h,wn(h,12,24),np.where(z_>.02,z_,0),swiatlo(((-.6,-.7,.4),'#a898e0',1.4,1.2),((.9,.3,.05),'#2f7bff',1.6,1.3),((0,0,1),'#201838',.4,1),bl=(((-.55,-.7,.5),'#ffffff',.5,40),)))
if '5' in co:   # Oczopląs: szachownica z wypukłych poduszek
    s=np.sin(lon*15)*np.sin(np.arcsin(y)*15);h=gl(s,-.25,.25)*.045+np.abs(s)**.6*.03;ja=gl(s,-.05,.05)[...,None];zapis(5,ja*1.0+hx('#221668')*(1-ja),h,wn(h,12,20),Z,swiatlo(((-.6,-.65,.45),'#22f0d0',1.9,1.1),((.9,.5,.05),'#ff48c0',1.9,1.1),((.1,-.1,1),'#5a70ff',.55,1.5),bl=(((-.55,-.7,.5),'#ffffff',.8,50),)))
if '6' in co:   # Kryształ: płaskie ścianki
    g=np.random.default_rng(4);sr=spirala(420,g,.045);m,kt=komorki(P,sr);v=sr[kt]+g.normal(size=(420,3))[kt]*.16;v/=np.linalg.norm(v,axis=-1,keepdims=True);e=np.stack([np.cos(lon),0*lon,-np.sin(lon)],-1);s_=np.stack([-y*np.sin(lon),c,-y*np.cos(lon)],-1);n_=np.stack(P,-1);dn=np.maximum((v*n_).sum(-1),.3)
    kr=np.exp(-(m/.008)**2);zapis(6,1-kr[...,None]*0,Z,Z+1,np.where(kr>.05,kr*.10,0),swiatlo(((-.6,-.65,.4),'#18e8c8',1.25,1.8),((.9,.45,.05),'#ff3fa4',1.25,1.8),((.4,-.8,.3),'#2f6cff',.9,2),((-.4,.8,.2),'#7a30ff',1.0,1.8),((0,0,1),'#141850',.35,1),bl=(((-.5,-.65,.6),'#ffffff',1.3,70),)),nn=(roz(-(v*e).sum(-1)/dn,1.1),roz(-(v*s_).sum(-1)/dn,1.1)))    # lekko wygładzone krawędzie ścianek: bez tego widać ząbki
