# Wygląd planet Velivo Orbit (velivo-orbit/planety). Potrzebne: numpy, scipy, pillow. Użycie: python planety-orbit.py <folder>. Światło, cień brzegu i połysk dokłada Orbit, więc tu jest sama powierzchnia i lekka wypukłość.
import sys,numpy as np
from PIL import Image
from scipy.ndimage import map_coordinates,gaussian_filter
N=440;S=N*2;Y,X=np.mgrid[0:S,0:S].astype(np.float32);x=(X+.5)/S*2-1;y=(Y+.5)/S*2-1;r2=x*x+y*y;z=np.sqrt(np.clip(1-r2,0,1));maska=r2<=1.02
def obr(p,a,b):
    x,y,z=p;a,b=np.radians(a),np.radians(b);x,y=x*np.cos(a)-y*np.sin(a),x*np.sin(a)+y*np.cos(a);return x*np.cos(b)+z*np.sin(b),y,-x*np.sin(b)+z*np.cos(b)
def szum(seed,p,baza=3,okt=6,g=.52):
    r=np.random.default_rng(seed);o=0;s=0;a=1
    for k in range(okt):
        f=baza*2**k;n=min(64,f*3+4);c=r.random((n,n,n)).astype(np.float32);q=[(v+1.3)*f for v in p];o=o+a*map_coordinates(c,[v.ravel() for v in q],order=1,mode='grid-wrap').reshape(S,S);s+=a;a*=g
    o=o/s;m=o[maska];return (o-m.mean())/m.std()
def gl(v,a,b): t=np.clip((v-a)/(b-a),0,1);return t*t*(3-2*t)
def hx(h): return np.array([int(h[i:i+2],16) for i in(1,3,5)],np.float32)/255
def paleta(v,*ks): ps=np.array([k[0] for k in ks]);c=np.array([hx(k[1]) for k in ks]);return np.stack([np.interp(v,ps,c[:,i]) for i in range(3)],-1)
def relief(im,h,moc): gy,gx=np.gradient(gaussian_filter(h,1.6));return im*np.clip(1+(gx+gy)*moc,.45,1.6)[...,None]
def kratery(p,seed,ile,rmin,rmax):
    r=np.random.default_rng(seed);h=np.zeros((S,S),np.float32);j=np.zeros((S,S),np.float32)
    for R in sorted(rmin*(rmax/rmin)**(r.random(ile)**2.6),reverse=True):   # od największych: młodszy, mniejszy krater zaciera starszy
        v=r.normal(size=3);v/=np.linalg.norm(v);v[2]=abs(v[2]);d=np.arccos(np.clip(p[0]*v[0]+p[1]*v[1]+p[2]*v[2],-1,1))/R
        w=1-gl(d,.9,1.25);h=h*(1-w)+R*(np.where(d<1,(np.clip(d,.45,1)**2-1)*.8,0)+np.exp(-((d-1.02)/.13)**2)*.45);j=j*(1-w)+np.where(d<1,-.16,0)+(np.exp(-np.clip(d-1,0,9)/.5)*(d>=1)*.45 if r.random()<.12 and R<.1 else 0)
    return h,j
def zap(n,im): 
    im=np.clip(im,0,1)*(.80+.20*z)[...,None];Image.fromarray((im*255).astype(np.uint8)).resize((N,N),Image.LANCZOS).save(f"{sys.argv[1]}/{n}.jpg",quality=88)
P=(x,y,z)
# 1 Księżyc
n=szum(1,P,2,7);m=gl(szum(2,P,1,4),.1,1.1);h,j=kratery(P,8,260,.014,.2);im=paleta(n*.6,(-2,"#8f909c"),(0,"#b9bac4"),(2,"#dcdce2"));im=im*(1-.38*m)[...,None]*(1+.35*j)[...,None];zap(1,relief(im,h*60+n*.5,.34))
# 2 Mars
p=obr(P,18,30);n=szum(11,p,2,7);m=szum(12,p,1,6);h,j=kratery(p,7,60,.02,.12);im=paleta(n*.7+m*.5,(-2,"#6e2f1f"),(-.4,"#a94f2c"),(.6,"#cf7440"),(2,"#eaa670"));cz=gl(-p[1]+n*.035,.86,.92)+gl(p[1]+n*.03,.92,.96);im=im*(1-cz[...,None])+hx("#f6efe8")*cz[...,None];zap(2,relief(im,h*40+n*.8,.3))
# 3 Ziemia
p=obr(P,-16,200);l=szum(26,p,1,8,.55);la=gl(l,.12,.24);n=szum(22,p,4,6);sz=np.abs(p[1]);im=paleta(l,(-2,"#0b2a66"),(-.3,"#14509c"),(.1,"#2f8fc4"));ziem=paleta(n*.35+sz*2.2,(-.6,"#3d7a3c"),(.5,"#5c9a4a"),(1.0,"#b59a5c"),(1.6,"#7f8a60"),(2.0,"#e9eef2"));im=im*(1-la[...,None])+ziem*la[...,None];lod=gl(sz+n*.02,.88,.94);im=im*(1-lod[...,None])+hx("#f3f8fc")*lod[...,None];im=relief(im,la*2+n*.5*la,.12);c=szum(24,(p[0]*1.0,p[1]*1.9,p[2]),2,7,.6);ch=gl(c,.35,1.5)*.88;zap(3,im*(1-ch[...,None])+ch[...,None])
# pasy planet gazowych: szerokość zaburzona wirami
def gaz(seed,p,ks,ile,wir,plama=None):
    t=szum(seed,(p[0]*1.1,p[1]*3.2,p[2]*1.1),2,6);f=szum(seed+1,(p[0]*.7,p[1]*9,p[2]*.7),2,5);sz=p[1]+t*wir;r=np.random.default_rng(seed);pr=np.interp(sz,np.linspace(-1.2,1.2,ile),gaussian_filter(r.random(ile),.55)*1.7-.35);im=paleta(pr+f*.07,*ks)
    if plama:
        a,b,R,kol=plama;d=np.hypot((p[0]-a)/1.75,(p[1]-b))/R;w=np.sin(d*9+np.arctan2(p[1]-b,p[0]-a)*2)*.05;m=gl(-d+w,-1.05,-.72);ob=np.exp(-((d-1.12)/.13)**2)*.5;im=im*(1-ob[...,None])+hx("#fff0dc")*ob[...,None];im=im*(1-m[...,None])+hx(kol)*(1-.25*d.clip(0,1))[...,None]*m[...,None]
    return im
zap(4,gaz(31,obr(P,-9,0),((0,"#7d4a34"),(.25,"#b87b52"),(.5,"#e2b98c"),(.75,"#f3e2c6"),(1,"#c98f63")),26,.022,(.28,.34,.15,"#c4552f")))
# 5 Wenus
p=obr(P,24,0);t=szum(41,(p[0]*.8,p[1]*2+p[0]*p[0]*.7,p[2]*.8),2,6,.5);zap(5,paleta(t,(-2,"#b8792f"),(-.4,"#dba956"),(.6,"#f2d490"),(2,"#fff4cf")))
# 6 Neptun
im=gaz(51,obr(P,-24,0),((0,"#1c3fa8"),(.4,"#2f6ce0"),(.7,"#4f9cf2"),(1,"#8fd0ff")),14,.03,(-.25,.28,.11,"#173388"));c=gl(szum(53,(lambda q:(q[0]*.6,q[1]*7,q[2]))(obr(P,-24,0)),2,5),1.1,2.2)*.6;zap(6,im*(1-c[...,None])+c[...,None])
# 7 Lawa
p=obr(P,12,60);n=szum(61,p,2,7);v=np.abs(szum(62,p,2,6));zy=np.exp(-(v/.10)**2);po=np.exp(-(v/.42)**2);im=paleta(n,(-2,"#120a10"),(0,"#2c1a20"),(2,"#59363a"));im=relief(im,n+v,.3);im=im+po[...,None]*hx("#c2300c")*.75;im=im*(1-zy[...,None])+zy[...,None]*paleta(n,(-2,"#ff7a1c"),(1,"#ffd35c"));zap(7,im)
# 8 Lodowa
p=obr(P,-30,120);n=szum(71,p,2,7);v=np.abs(szum(72,p,2,7,.45));sp=np.exp(-(v/.05)**2);im=paleta(n,(-2,"#6fb4d6"),(0,"#b5e2f2"),(2,"#f4fdff"));im=im*(1-.6*sp[...,None])+hx("#2f7fb0")*.6*sp[...,None];zap(8,relief(im,n-sp,.22))
# 9 Fioletowa mgławicowa
p=obr(P,28,0);im=gaz(81,p,((0,"#3a1a78"),(.35,"#7a3fc4"),(.65,"#c56fd8"),(1,"#ffc0e0")),16,.075);zap(9,im)
# 10 Saturn: powierzchnia i osobno pierścień z przezroczystością (cały obraz = 2 promienie kuli w każdą stronę); przód i tył pierścienia przechodzi za kulą
zap(10,gaz(91,obr(P,18,0),((0,"#a98656"),(.4,"#d6b77e"),(.7,"#efdcae"),(1,"#fff3d2")),20,.008))
# --- wymyślone ---
# 11 Velora: szmaragdowy ocean i miętowe zorze, jak barwy Velivo
p=obr(P,-20,40);n=szum(101,p,2,7);t=szum(102,(p[0]*.9,p[1]*2.4,p[2]*.9),2,6);im=paleta(n*.8,(-2,"#06323c"),(-.3,"#0c6460"),(.7,"#1f9a80"),(2,"#7fe0b8"));w=np.exp(-((np.sin(p[1]*7+t*1.1))/.16)**2)*gl(szum(103,p,2,5),-.6,1.2);im=1-(1-im)*(1-w[...,None]*hx("#7dffd8")*.85);zap(11,relief(im,n,.14))
# 12 Nokturna: ciemny glob, na którym świeci życie
p=obr(P,14,80);n=szum(111,p,1,8,.55);la=gl(n,.05,.2);im=paleta(n,(-2,"#070b26"),(0,"#101a4a"),(2,"#24306e"))*(1-la[...,None])+paleta(n,(0,"#1a1a3c"),(2,"#39305f"))*la[...,None];br=np.exp(-((n-.12)/.06)**2);g2=np.random.default_rng(5);pk=np.zeros((S,S),np.float32);iy=g2.integers(0,S,9000);ix=g2.integers(0,S,9000);ok=(g2.random(9000)<(la*gl(szum(113,p,3,5),.1,1.4))[iy,ix]);pk[iy[ok],ix[ok]]=g2.random(ok.sum())**2;bl=gaussian_filter(pk,1.5)*16+gaussian_filter(pk,7)*60;im=im+(br*.55)[...,None]*hx("#2fd6e8")+np.clip(bl,0,1.2)[...,None]*hx("#ffd98a");zap(12,im)
# 13 Koralis: koralowe rafy i turkusowe laguny
p=obr(P,-12,150);n=szum(121,p,2,8,.56);v=np.abs(szum(122,p,3,6));la=gl(n,-.25,.0);im=paleta(n,(-2.4,"#0b5f86"),(-1,"#1599b0"),(-.25,"#6fe6d6"))*(1-la[...,None])+paleta(n-.5*np.exp(-(v/.25)**2),(-.6,"#b23a5a"),(.3,"#f2706c"),(1.2,"#ffab8a"),(2.2,"#ffe6cf"))*la[...,None];zap(13,relief(im,n*la-np.exp(-(v/.12)**2)*la,.26))
# 14 Zefira: złoto i granat zmieszane wiatrem jak marmur
p=obr(P,34,0);a1=szum(131,(p[0],p[1]*1.4,p[2]),2,4);a2=szum(132,(p[0],p[1]*1.4,p[2]),2,4);t=np.sin((p[1]*3.2+a1*.75)*2.1+np.sin(p[0]*3+a2*1.2)*1.1);f=szum(133,p,6,4);im=paleta(t+f*.06,(-1,"#0f2350"),(-.45,"#23548f"),(0,"#e9dcc0"),(.4,"#e8a94a"),(1,"#a8541f"));zap(14,im)
# pierścień Saturna
W=N*4;yy,xx=np.mgrid[0:W,0:W].astype(np.float32);u=(xx+.5)/W*4-2;v=(yy+.5)/W*4-2;a=np.radians(-18);uu=u*np.cos(a)-v*np.sin(-a);uu=u*np.cos(a)+v*np.sin(a);vv=(-u*np.sin(a)+v*np.cos(a))/.24;d=np.hypot(uu,vv)
g=np.random.default_rng(3);pr=gaussian_filter(g.random(700),2.2);pr=(pr-pr.min())/(pr.max()-pr.min());t=np.interp(d,np.linspace(1.18,1.92,700),pr);al=gl(d,1.18,1.24)*(1-gl(d,1.86,1.92))*(.35+.6*t)*(1-.85*np.exp(-((d-1.64)/.018)**2));al=np.where((u*u+v*v<1)&(vv<0),0,al)
c=paleta(t,(0,"#a68a63"),(.5,"#d9c094"),(1,"#fff0cf"));o=np.dstack([c,al]);Image.fromarray((np.clip(o,0,1)*255).astype(np.uint8)).resize((W//2,W//2),Image.LANCZOS).save(f"{sys.argv[1]}/pierscien.png",optimize=True)
