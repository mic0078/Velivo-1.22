# Tła Velivo Orbit (velivo-orbit/tla). Potrzebne: numpy, scipy, pillow. Zapisuje 1.png-6.png i 8.png-10.png oraz jasne z literą j (7 w Orbicie to własny obraz użytkownika), potem JPG o jakości 86.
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

# 8 Gromada gwiazd: niebieskie, rozświetlone obłoki wokół kilku jasnych gwiazd
def slonce(im,x,y,r,kol,moc=1.0):
    d=np.hypot(X-x,Y-y); blask=np.exp(-(d/(r*1.1))**2)+.42*np.exp(-d/(r*3.2))+.16*np.exp(-d/(r*11)); dx,dy=np.abs(X-x),np.abs(Y-y); smuga=np.exp(-dy/1.1)*np.exp(-dx/(r*7))+np.exp(-dx/1.1)*np.exp(-dy/(r*7))
    im=scr(im,np.clip(blask*moc,0,1)[...,None]*hx(kol)); return scr(im,np.clip(np.exp(-(d/(r*.62))**2)+.4*smuga,0,1)[...,None]*np.ones(3)*moc)
im=grad(["#0b1534","#141338","#0a1c30"]); n=szum(71,7,4);n2=szum(72,7,9,.6);wl=szum(73,6,3,.5,3.0)
gr=[(1330,300,9,"#a9c8ff",1.0),(1560,430,8,"#b4d0ff",.95),(1430,560,7,"#9fc0ff",.9),(1690,250,6,"#c4d8ff",.85),(1190,470,6,"#b0c8ff",.8),(1600,690,5.5,"#a8c4ff",.8),(1290,730,4.5,"#d0dcff",.7),(420,820,6,"#c8b8ff",.75),(270,640,4.5,"#d8ccff",.65),(560,930,4,"#c0c8ff",.6)]
ob=np.zeros((H,W),np.float32)
for x,y,r1,k,m in gr: ob+=m*np.exp(-(np.hypot(X-x,Y-y)/(r1*30))**1.35)
im=scr(im,(np.clip(ob,0,1.4)*(.18+1.0*gl(n*.6+wl*.4,.34,.7)))[...,None]*hx("#4f86dc")*.62); im=scr(im,(np.clip(ob,0,1)*gl(n2,.46,.74))[...,None]*hx("#9a8cf0")*.34); im=scr(im,gl(szum(74,6,3),.55,.85)[...,None]*hx("#2a6a86")*.26)
im=gwiazdy(im,75,1500,np.clip(.2+ob*.7,0,1)); im=gwiazdy(im,76,350)
for g1 in gr: im=slonce(im,*g1)
zap("8",im)
# 9 Mgławica Oriona: ciepłe serce, różowe skrzydła i ciemna zatoka
im=grad(["#0d1432","#1b1236","#0c1c30"]); n=szum(81,7,4);n2=szum(82,7,7,.6);n3=szum(83,6,3); cx,cy=1180,470
k=np.radians(-24); xx=(X-cx)+(n3-.5)*420; yy=(Y-cy)+(n-.5)*380; u=xx*np.cos(k)-yy*np.sin(k); v=xx*np.sin(k)+yy*np.cos(k)
skrz=np.exp(-((np.abs(v+np.abs(u)**1.25*.10-20)/235)**1.7))*np.exp(-(np.abs(u)/760)**2.2); serce=np.exp(-np.hypot(u/250,v/165)**1.6); nit=1-np.abs(2*szum(84,6,5,.55)-1)
im=scr(im,(skrz*(.25+1.0*gl(n2,.3,.74)))[...,None]*hx("#a0508c")*.7); im=scr(im,(skrz*gl(n,.42,.76))[...,None]*hx("#4a6ad0")*.55); im=scr(im,(np.exp(-np.hypot(u/420,v/270)**1.7)*(.35+.8*gl(n2,.3,.72)))[...,None]*hx("#f08a78")*.6)
im=scr(im,(serce*(.55+.5*n))[...,None]*hx("#ffd79a")*.8); im=scr(im,(skrz*gl(nit,.86,.99))[...,None]*hx("#ffc0b0")*.2)
zat=np.exp(-(((u-70)/150)**2+((v+185)/110)**2))*gl(n2,.36,.6); im*=(1-.6*np.clip(zat,0,1)-.38*gl(n3,.56,.76)*np.clip(skrz*1.2-serce,0,1))[...,None]
im=gwiazdy(im,85,1300,np.clip(.35+skrz*.5,0,1))
for g1 in [(1172,462,3.6,"#fff0d8",.9),(1194,474,3.2,"#fff4e6",.85),(1181,488,2.8,"#ffe9d0",.8),(1206,455,2.6,"#fff4e6",.75),(330,240,4.5,"#a8c4ff",.7),(1660,850,4.5,"#ffc8b0",.65)]: im=slonce(im,*g1)
zap("9",im)
# 10 Planeta z pierścieniami: światło z lewej u góry, pierścienie przed i za kulą
im=grad(["#0c1634","#191440","#0c2032"]); im=scr(im,(gl(szum(91,6,3),.45,.82)*np.exp(-np.hypot((X-420)/760,(Y-300)/520)**2))[...,None]*hx("#3a5cc0")*.5); im=scr(im,(gl(szum(92,6,3),.45,.82)*gl(X,900,1900))[...,None]*hx("#7a3f9e")*.4); im=gwiazdy(im,95,1200)
cx,cy,R=1430,610,265; k=np.radians(-17); xx=(X-cx)*np.cos(k)+(Y-cy)*np.sin(k); yy=-(X-cx)*np.sin(k)+(Y-cy)*np.cos(k); d=np.hypot(xx,yy); q=np.hypot(xx,yy/.27)/R
rr=np.random.default_rng(97); f=gaussian_filter(rr.random(4000),7); f=(f-f.min())/(f.max()-f.min()); prof=np.interp(q,np.linspace(1.2,2.45,4000),.35+.65*f,0,0)*gl(q,1.24,1.32)*(1-gl(q,2.26,2.42))*(1-.85*np.exp(-((q-1.98)/.028)**2))*(.55+.45*gl(q,1.3,1.6))
kr=np.clip((q-1.25)/1.15,0,1)[...,None]; barw=hx("#ffe2b8")*(1-kr)+hx("#b9a4f4")*kr
kula=gl(R-d,-1.2,1.2); z=np.sqrt(np.clip(1-(d/R)**2,0,1)); nx,ny=(X-cx)/R,(Y-cy)/R; sw=np.clip(-.62*nx-.5*ny+.62*z,0,1)
pasy=.5+.5*np.sin(yy/R*21+1.6*np.sin(yy/R*7)+(szum(98,6,6,.55,.5)-.5)*2.6); pl=(hx("#d9b094")*pasy[...,None]+hx("#a883b4")*(1-pasy)[...,None]); pl=pl*(.05+.72*sw**.85)[...,None]
cien=np.exp(-((yy/.27-R*1.05*np.sqrt(np.clip(1-(xx/(R*1.7))**2,0,1))*.42)/(R*.16))**2)*.45; pl*=(1-cien)[...,None]; pl=scr(pl,(np.exp(-(R-d).clip(0)/16)*np.clip(sw*1.6+.1,0,1))[...,None]*hx("#8fc4ff")*.55)
tyl=(yy<0); pcien=1-.85*gl(((X-cx)*.62+(Y-cy)*.5)/R,.35,.8)*gl(R*1.02-np.abs(-(X-cx)*.5+(Y-cy)*.62)/.8,-14,14)
def pier(im,m): a=(prof*m)[...,None]; return im*(1-a*.72)+barw*a*.58*pcien[...,None]
im=scr(im,np.exp(-np.clip(d-R,0,None)/60)[...,None]*hx("#5a6ae0")*.28); im=pier(im,tyl.astype(np.float32)); im=im*(1-kula[...,None])+pl*kula[...,None]; im=pier(im,(~tyl).astype(np.float32))
dk=np.hypot(X-430,Y-250);R2=46;z=np.sqrt(np.clip(1-(dk/R2)**2,0,1));sw=np.clip(-.62*(X-430)/R2-.5*(Y-250)/R2+.62*z,0,1);ks=gl(R2-dk,-1,1)[...,None]; im=im*(1-ks)+ks*(hx("#c8d4f0")*(.05+.8*sw*(.75+.5*szum(99,6,30)))[...,None]); zap("10",im)
