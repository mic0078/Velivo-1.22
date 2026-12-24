# Tła Velivo Orbit (velivo-orbit/tla). Potrzebne: numpy, scipy, pillow. Zapisuje 1.png-6.png i jasne 1j.png-6j.png, potem JPG o jakości 86.
import numpy as np
from PIL import Image,ImageFilter
from scipy.ndimage import gaussian_filter
W,H=1920,1080
Y,X=np.mgrid[0:H,0:W].astype(np.float32)
def szum(seed,okt=6,baza=4,g=.55,rx=1.0):
    r=np.random.default_rng(seed);o=np.zeros((H,W),np.float32);a=1;s=0
    for k in range(okt):
        n=baza*2**k; z=Image.fromarray((r.random((max(2,int(n*H/W*rx))+2,n+2))*255).astype(np.uint8)).resize((W,H),Image.BICUBIC); o+=a*np.asarray(z,np.float32)/255; s+=a; a*=g
    return o/s
def gl(x,a,b): t=np.clip((x-a)/(b-a),0,1); return t*t*(3-2*t)
def hx(h): return np.array([int(h[i:i+2],16) for i in(1,3,5)],np.float32)/255
def grad(cs):
    t=(X/W+Y/H)/2; o=np.zeros((H,W,3),np.float32)
    ps=np.linspace(0,1,len(cs))
    for c in range(3): o[...,c]=np.interp(t,ps,[hx(k)[c] for k in cs])
    return o
def gwiazdy(im,seed,ile,waga=None,maxr=1.0):
    r=np.random.default_rng(seed); l=np.zeros((H,W,3),np.float32); n=0
    x=r.integers(2,W-2,ile*4);y=r.integers(2,H-2,ile*4)
    if waga is not None: k=r.random(ile*4)<waga[y,x]; x,y=x[k],y[k]
    x,y=x[:ile],y[:ile]; b=(r.random(len(x))**5)*.85+.12
    kol=np.array([[1,1,1],[.8,.88,1],[1,.92,.8],[.88,.82,1]])[r.integers(0,4,len(x))]
    np.add.at(l,(y,x),(b[:,None]*kol).astype(np.float32))
    p=Image.fromarray((np.clip(l,0,1)*255).astype(np.uint8)); r1=np.asarray(p.filter(ImageFilter.GaussianBlur(.7)),np.float32)/255*1.9
    d=np.where((b>.62)[:,None],l[y,x],0); l2=np.zeros_like(l); np.add.at(l2,(y,x),d); po=np.zeros_like(l)
    for s,g in((2.2,14),(6,34)): 
        for c in range(3): po[...,c]+=gaussian_filter(l2[...,c],s)*g*.55
    return im+r1+po*maxr
def zap(n,im):
    def pisz(n,o): Image.fromarray((np.clip(o+(np.random.default_rng(9).random(o.shape)-.5)/255,0,1)*255+.5).clip(0,255).astype(np.uint8)).save(n+".png")
    pisz(n,im); pisz(n+"j",jasne(np.clip(im,0,1)))
# wersja do jasnego wyglądu: jasna przestrzeń, mgławice zostają barwą, a najjaśniejsze miejsca i gwiazdy bielą. Przestrzeń jest liliowo-błękitna, nie biała, żeby nie raziła; ciemne napisy są czytelne bez mgły
def jasne(a):
    m=a.max(2);n=a.min(2);lo=np.percentile(m,5);hi=max(np.percentile(m,99),lo+.3);k=np.clip((m-n)/np.maximum(m,1e-3)*1.6,0,1)[...,None]
    barwa=(1-(1-a/np.maximum(m,1e-3)[...,None])*1.15)*.88*k+np.array([.60,.52,.93])*(1-k);s=(np.clip((m-lo)/(hi-lo),0,1)**.75*.7+.04)[...,None];g=np.clip((n-.5)/.3,0,1)[...,None]
    return ((np.array([.84,.845,.945])*(1-s)+barwa*s)*(1-g)+g).astype(np.float32)
def scr(a,b): return 1-(1-np.clip(a,0,1))*(1-np.clip(b,0,1))
# 1 Droga Mleczna
def pas(jasny=False):
    k=np.radians(-28);u=(X-W/2)*np.cos(k)+(Y-H/2)*np.sin(k);v=-(X-W/2)*np.sin(k)+(Y-H/2)*np.cos(k)
    n1=szum(1,7,5);n2=szum(2,7,8,.6);n3=szum(3,6,3)
    v=v+(n3-.5)*170; g=np.exp(-(v/210)**2);r=np.exp(-(v/95)**2); ciem=gl(n2,.50,.68)*np.exp(-((v+10)/75)**2)
    return u,v,n1,n2,g,r,ciem
u,v,n1,n2,g,r,ciem=pas()
im=grad(["#0c1430","#171238","#0b1a2c"])
mg=g*(.35+1.1*gl(n1,.3,.75)); jad=np.exp(-((u-60)/420)**2)
im=scr(im,mg[...,None]*(hx("#4a4a9e")*.62)); im=scr(im,(r*gl(n1,.32,.8)*(.35+.65*jad))[...,None]*hx("#c79ad0")*.62); im=scr(im,(r*jad*gl(n1,.4,.85))[...,None]*hx("#ffd9a8")*.42)
im*=(1-.72*ciem)[...,None]; im=gwiazdy(im,5,2600,np.clip(.12+g*.9,0,1)); im=gwiazdy(im,6,500); zap("1",im)
# 2 Mglawica
a=szum(11,7,3);b=szum(12,7,4);c=szum(13,7,3);d=szum(14,6,6)
im=grad(["#101a3c","#1c1240","#0d2430"]); m1=gl(a+.35*(d-.5),.48,.78);m2=gl(b+.35*(d-.5),.5,.8);m3=gl(c,.54,.8)
im=scr(im,m1[...,None]*hx("#7a3f9e")*.75);im=scr(im,m2[...,None]*hx("#1f8d8a")*.62);im=scr(im,m3[...,None]*hx("#e0668a")*.45);im*=(1-.45*gl(d,.55,.75)*gl(a,.4,.7))[...,None]
im=gwiazdy(im,15,1100);zap("2",im)
# 3 Spokojne gwiazdy (kolory Velivo)
im=grad(["#1E3A5F","#3a2a68","#4B2A6B","#24553F"])*.82; m=szum(21,5,2); im=scr(im,gl(m,.45,.8)[...,None]*hx("#6a5ac0")*.22); im=gwiazdy(im,22,900); zap("3",im)
# 4 Galaktyka spiralna
im=grad(["#0b1230","#130f30","#0c1a2e"]);cx,cy=W*.5,H*.5;x=(X-cx);y=(Y-cy)*1.75;k=np.radians(20);xr=x*np.cos(k)-y*np.sin(k);yr=x*np.sin(k)+y*np.cos(k);R=np.hypot(xr,yr)+1;f=np.arctan2(yr,xr)
n=szum(31,7,8);ram=.5+.5*np.cos(2*(f-2.6*np.log(R/60))+(n-.5)*3.2); en=np.exp(-R/430)
im=scr(im,(ram**1.6*en*gl(n,.25,.75)*np.clip(R/120,0,1))[...,None]*hx("#7d8cf0")*1.15);im=scr(im,(ram**4*en*gl(n,.4,.8))[...,None]*hx("#f08bb5")*.7);im=scr(im,np.exp(-(R/110)**1.3)[...,None]*hx("#ffe0b0")*.85);im=scr(im,np.exp(-R/330)[...,None]*hx("#5a4aa8")*.5)
im=gwiazdy(im,32,1500,np.clip(.25+en*ram*2,0,1));zap("4",im)
# 5 Zorza nad planeta
im=grad(["#0c1836","#10213f","#0a1428"]);z=np.zeros((H,W,3),np.float32)
for i,(kl,yy,w) in enumerate((("#3fe0b0",430,1),("#5a7cf0",330,.75),("#b06ae0",240,.6))):
    n=szum(41+i,5,3);lin=yy+150*np.sin(X/W*5+i*1.7)+(n-.5)*260;dy=lin-Y;pr=.55+.45*szum(51+i,5,40,.6,.05);z+=(np.exp(-np.clip(dy,0,None)/170)*gl(dy,-26,8)*pr*w)[...,None]*hx(kl)*.62
im=gwiazdy(im,45,900,gl(H-Y,120,500));im=scr(im,z);dd=np.hypot(X-W*.5,Y-(H+1750));pl=gl(2000-dd,-1.5,1.5);atm=np.exp(-np.clip(dd-2000,0,None)/34)*(1-pl);im=im*(1-pl[...,None])+pl[...,None]*(hx("#0a1730")+np.exp(-(2000-dd)/40)[...,None]*hx("#2a6a9a")*.8);im=scr(im,atm[...,None]*hx("#5fc3ff")*.7);zap("5",im)

# 6: czasoprzestrzeń - głęboka czerń z fioletową mgławicą; siatkę rysuje Orbit
im=np.ones((H,W,3),np.float32)*hx("#0a0b1d"); m=szum(61,5,2); z=np.exp(-(((X-W*.8)/(W*.34))**2+((Y-H*.76)/(H*.55))**2)); z2=np.exp(-(((X-W*.12)/(W*.3))**2+((Y-H*.2)/(H*.45))**2))
im=scr(im,(z*(.55+.6*m))[...,None]*hx("#4a3486")*.62); im=scr(im,(z2*(.4+.7*m))[...,None]*hx("#23407e")*.38); im=gwiazdy(im,62,620); im=gwiazdy(im,63,130); zap("6",im)
