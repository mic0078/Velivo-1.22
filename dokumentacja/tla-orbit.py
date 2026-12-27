# Tła Velivo Orbit (velivo-orbit/tla). Potrzebne: numpy, scipy, pillow. Użycie: python tla-orbit.py <folder>. Zapisuje 1.jpg-6.jpg i 8.jpg-16.jpg oraz jasne z literą j (7 w Orbicie to własny obraz użytkownika). Obraz ma 2880x1620, bo tło w ruchu jest powiększane; wymiary i położenia we wzorach są nadal w punktach obrazu 1920x1080, a S mówi, ile razy gęściej jest liczony.
import sys,numpy as np
from PIL import Image
from scipy.ndimage import gaussian_filter
W,H=1920,1080;S=1.5;PW,PH=int(W*S),int(H*S)
Y,X=np.mgrid[0:PH,0:PW].astype(np.float32)/np.float32(S)
def szum(seed,okt=6,baza=4,g=.55,rx=1.0):
    r=np.random.default_rng(seed);o=np.zeros((PH,PW),np.float32);a=1;s=0
    def war(k): n=baza*2**k; return np.asarray(Image.fromarray((r.random((max(2,int(n*H/W*rx))+2,n+2))*255).astype(np.uint8)).resize((PW,PH),Image.BICUBIC),np.float32)/255
    for k in range(okt): o+=a*war(k); s+=a; a*=g
    return o/s+(war(okt)-.5)*a/s    # jedna drobniejsza warstwa więcej, bez zmiany jasności
def gl(x,a,b): t=np.clip((x-a)/(b-a),0,1); return t*t*(3-2*t)
def hx(h): return np.array([int(h[i:i+2],16) for i in(1,3,5)],np.float32)/255
def grad(cs):
    t=(X/W+Y/H)/2; o=np.zeros((PH,PW,3),np.float32)
    ps=np.linspace(0,1,len(cs))
    for c in range(3): o[...,c]=np.interp(t,ps,[hx(k)[c] for k in cs])
    return o
def gwiazdy(im,seed,ile,waga=None,maxr=1.0):
    r=np.random.default_rng(seed); l=np.zeros((PH,PW,3),np.float32); P=lambda v:(v*S).astype(int)
    x=r.integers(2,W-2,ile*4);y=r.integers(2,H-2,ile*4)
    if waga is not None: k=r.random(ile*4)<waga[P(y),P(x)]; x,y=x[k],y[k]
    x,y=P(x[:ile]),P(y[:ile]); b=(r.random(len(x))**5)*.85+.12
    kol=np.array([[1,1,1],[.8,.88,1],[1,.92,.8],[.88,.82,1]])[r.integers(0,4,len(x))]; rdz=.8*S/1.5*1.1; r1=np.zeros_like(l); po=np.zeros_like(l)    # rdzeń gwiazdy ostrzejszy niż dawniej (.7 punktu), a jasność ta sama
    np.add.at(l,(y,x),(b[:,None]*kol).astype(np.float32)); l=np.clip(l,0,1); d=np.where((b>.62)[:,None],l[y,x],0); l2=np.zeros_like(l); np.add.at(l2,(y,x),d)
    for c in range(3):
        r1[...,c]=gaussian_filter(l[...,c],rdz)*1.9*(rdz/.7)**2
        for s,g in((2.2,14),(6,34)): po[...,c]+=gaussian_filter(l2[...,c],s*S)*g*.55*S*S
    return im+r1+po*maxr
def zap(n,im):
    def pisz(n,o): Image.fromarray((np.clip(o+(np.random.default_rng(9).random(o.shape)-.5)/255,0,1)*255+.5).clip(0,255).astype(np.uint8)).save(sys.argv[1]+"/"+n+".jpg",quality=88)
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
im=grad(["#0c1836","#10213f","#0a1428"]);z=np.zeros((PH,PW,3),np.float32)
for i,(kl,yy,w) in enumerate((("#3fe0b0",430,1),("#5a7cf0",330,.75),("#b06ae0",240,.6))):
    n=szum(41+i,5,3);lin=yy+150*np.sin(X/W*5+i*1.7)+(n-.5)*260;dy=lin-Y;pr=.55+.45*szum(51+i,5,40,.6,.05);z+=(np.exp(-np.clip(dy,0,None)/170)*gl(dy,-26,8)*pr*w)[...,None]*hx(kl)*.62
im=gwiazdy(im,45,900,gl(H-Y,120,500));im=scr(im,z);dd=np.hypot(X-W*.5,Y-(H+1750));pl=gl(2000-dd,-1.5,1.5);atm=np.exp(-np.clip(dd-2000,0,None)/34)*(1-pl);im=im*(1-pl[...,None])+pl[...,None]*(hx("#0a1730")+np.exp(-(2000-dd)/40)[...,None]*hx("#2a6a9a")*.8);im=scr(im,atm[...,None]*hx("#5fc3ff")*.7);zap("5",im)

# 6: czasoprzestrzeń - głęboka czerń z fioletową mgławicą; siatkę rysuje Orbit
im=np.ones((PH,PW,3),np.float32)*hx("#0a0b1d"); m=szum(61,5,2); z=np.exp(-(((X-W*.8)/(W*.34))**2+((Y-H*.76)/(H*.55))**2)); z2=np.exp(-(((X-W*.12)/(W*.3))**2+((Y-H*.2)/(H*.45))**2))
im=scr(im,(z*(.55+.6*m))[...,None]*hx("#4a3486")*.62); im=scr(im,(z2*(.4+.7*m))[...,None]*hx("#23407e")*.38); im=gwiazdy(im,62,620); im=gwiazdy(im,63,130); zap("6",im)

# 8 Gromada gwiazd: niebieskie, rozświetlone obłoki wokół kilku jasnych gwiazd
def slonce(im,x,y,r,kol,moc=1.0):
    d=np.hypot(X-x,Y-y); blask=np.exp(-(d/(r*1.1))**2)+.42*np.exp(-d/(r*3.2))+.16*np.exp(-d/(r*11)); dx,dy=np.abs(X-x),np.abs(Y-y); smuga=np.exp(-dy/1.1)*np.exp(-dx/(r*7))+np.exp(-dx/1.1)*np.exp(-dy/(r*7))
    im=scr(im,np.clip(blask*moc,0,1)[...,None]*hx(kol)); return scr(im,np.clip(np.exp(-(d/(r*.62))**2)+.4*smuga,0,1)[...,None]*np.ones(3)*moc)
im=grad(["#0b1534","#141338","#0a1c30"]); n=szum(71,7,4);n2=szum(72,7,9,.6);wl=szum(73,6,3,.5,3.0)
gr=[(1330,300,9,"#a9c8ff",1.0),(1560,430,8,"#b4d0ff",.95),(1430,560,7,"#9fc0ff",.9),(1690,250,6,"#c4d8ff",.85),(1190,470,6,"#b0c8ff",.8),(1600,690,5.5,"#a8c4ff",.8),(1290,730,4.5,"#d0dcff",.7),(420,820,6,"#c8b8ff",.75),(270,640,4.5,"#d8ccff",.65),(560,930,4,"#c0c8ff",.6)]
ob=np.zeros((PH,PW),np.float32)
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
pasy=.5+.5*np.sin(yy/R*21+1.6*np.sin(yy/R*7)+(szum(98,6,6,.55,.5)-.5)*2.6); pl=(hx("#e6b98c")*pasy[...,None]+hx("#9a6fb4")*(1-pasy)[...,None]); pl=pl*(.05+.98*sw**.85)[...,None]
cien=np.exp(-((yy/.27-R*1.05*np.sqrt(np.clip(1-(xx/(R*1.7))**2,0,1))*.42)/(R*.16))**2)*.45; pl*=(1-cien)[...,None]; pl=scr(pl,(np.exp(-(R-d).clip(0)/16)*np.clip(sw*1.6+.1,0,1))[...,None]*hx("#8fc4ff")*.55)
tyl=(yy<0); pcien=1-.85*gl(((X-cx)*.62+(Y-cy)*.5)/R,.35,.8)*gl(R*1.02-np.abs(-(X-cx)*.5+(Y-cy)*.62)/.8,-14,14)
def pier(im,m): a=(prof*m)[...,None]; return im*(1-a*.72)+barw*a*.72*pcien[...,None]
im=scr(im,np.exp(-np.clip(d-R,0,None)/60)[...,None]*hx("#5a6ae0")*.28); im=pier(im,tyl.astype(np.float32)); im=im*(1-kula[...,None])+pl*kula[...,None]; im=pier(im,(~tyl).astype(np.float32))
dk=np.hypot(X-430,Y-250);R2=46;z=np.sqrt(np.clip(1-(dk/R2)**2,0,1));sw=np.clip(-.62*(X-430)/R2-.5*(Y-250)/R2+.62*z,0,1);ks=gl(R2-dk,-1,1)[...,None]; im=im*(1-ks)+ks*(hx("#c8d4f0")*(.05+.8*sw*(.75+.5*szum(99,6,30)))[...,None]); zap("10",im)
# 11 Zaćmienie: ciemna kula, korona i błysk na brzegu
im=grad(["#0a1230","#17123a","#0b1a2e"]); n=szum(111,7,4);n2=szum(112,7,6,.6); cx,cy,R=1440,430,185; dx,dy=X-cx,Y-cy; d=np.hypot(dx,dy); f=np.arctan2(dy,dx)
im=scr(im,(gl(n,.42,.76)*np.exp(-(d/900)**2))[...,None]*hx("#6a3f9e")*.55); im=scr(im,(gl(n2,.46,.76)*np.exp(-np.hypot((X-380)/620,(Y-760)/420)**2))[...,None]*hx("#1f7d92")*.5); im=gwiazdy(im,115,1300,np.clip(.3+d/900,0,1)); im=gwiazdy(im,116,250)
rk=np.random.default_rng(117); prom=np.zeros_like(f)
for k in range(2,34): prom+=rk.normal()*k**-.62*np.cos(k*f+rk.random()*6.28)
prom=gl(prom,-1.6,1.9); o=np.clip(d-R,0,None)
im=scr(im,(np.exp(-o/22)*.95+np.exp(-o/85)*(.22+.6*prom)+np.exp(-o/260)*.26*(.4+.8*prom))[...,None]*(hx("#fff0dc")*np.exp(-o/70)[...,None]+hx("#9aa4ff")*(1-np.exp(-o/70))[...,None]))
ks=gl(R-d,-1.2,1.2)[...,None]; im=im*(1-ks)+ks*(hx("#0c0d22")+np.exp(-(R-d).clip(0)/9)[...,None]*hx("#6a5ac0")*.35)
im=slonce(im,cx-R*np.cos(.72),cy-R*np.sin(.72),15,"#fff2dc",1.0); zap("11",im)
# 12 Kometa: jasna głowa, prosty błękitny warkocz i szerszy, wygięty, złoty
im=grad(["#0b1636","#171340","#0c2234"]); n=szum(121,7,4); im=scr(im,(gl(n,.46,.8)*gl(Y+X*.25,500,1300))[...,None]*hx("#5a3a9a")*.42); im=scr(im,(gl(szum(122,6,3),.48,.82))[...,None]*hx("#1d5f8a")*.36); im=gwiazdy(im,125,1500); im=gwiazdy(im,126,300)
hx0,hy0=1330,700; k=np.radians(-43); u=(X-hx0)*np.cos(k)+(Y-hy0)*np.sin(k); v=-(X-hx0)*np.sin(k)+(Y-hy0)*np.cos(k); up=np.clip(u,0,None); start=gl(u,-14,26)
wl=np.zeros((PH,PW),np.float32)
for i,(sk,am) in enumerate(((.085,1),(.03,.8),(-.03,.7),(-.075,.6),(.055,.55),(.0,.9))): wl+=am*np.exp(-((v-sk*up-5*np.sin(up/75+i*2))/(5+up*.024))**2)
niebo=wl*np.exp(-up/520)*start*(.75+.5*szum(123,6,8)); vz=v-(up/1000)**1.7*330; zlo=np.exp(-(np.abs(vz)/(14+up*.17))**1.7)*np.exp(-up/430)*start*(.6+.75*szum(124,7,7,.6))
im=scr(im,zlo[...,None]*hx("#ffc48c")*.9); im=scr(im,np.clip(niebo,0,1.3)[...,None]*hx("#7cc0ff")*.78); d=np.hypot(X-hx0,Y-hy0); im=scr(im,(np.exp(-(d/62)**1.2))[...,None]*hx("#8fe6e0")*.8); im=scr(im,np.exp(-(d/19)**2)[...,None]*hx("#ffffff")); zap("12",im)
# 13 Błękitna planeta: morza, lądy i chmury na kuli, w oddali księżyc
from scipy.ndimage import map_coordinates
im=grad(["#0a1430","#16143c","#0a1e34"]); im=scr(im,(gl(szum(131,6,3),.46,.82)*gl(X,700,1700))[...,None]*hx("#5a3a9a")*.45); im=gwiazdy(im,135,1500); im=gwiazdy(im,136,280)
cx,cy,R=430,800,430; dx,dy=(X-cx)/R,(Y-cy)/R; r2=np.sqrt(dx*dx+dy*dy); z=np.sqrt(np.clip(1-r2**2,0,1)); a=np.radians(24); x1=dx*np.cos(a)+dy*np.sin(a); y1=-dx*np.sin(a)+dy*np.cos(a); lon=np.arctan2(x1,z+1e-4); lat=np.arcsin(np.clip(y1,-1,1))
def nak(s,sx=300,sy=300,ox=0): return map_coordinates(s,[(H/2+lat*sy)*S,(W/2+(lon+ox)*sx)*S],order=1,mode='reflect')
kula=r2<1; pr=lambda s,p: float(np.percentile(s[kula],p)); l0=nak(szum(132,7,6,.55)); p1=pr(l0,70); lad=gl(l0,p1,p1+.03); wys=nak(szum(133,7,12,.6)); zaw=nak(szum(137,5,4),300,300); m0=szum(134,8,7,.62,.45); c0=nak(m0,300,300)+(zaw-.5)*.42; ch=gl(c0,pr(c0,50),pr(c0,94))**1.15; ch=np.clip(ch+gl(np.abs(lat),1.15,1.4)*.8,0,1)
sw=np.clip(.42*dx-.62*dy+.66*z,0,1); morze=hx("#12408a")*(.7+.5*z[...,None])+hx("#2f9fc4")*(gl(l0,p1-.09,p1)*.3)[...,None]; grunt=hx("#3f7f5c")*(1-wys)[...,None]*1.25+hx("#b99a6c")*wys[...,None]
pl=morze*(1-lad[...,None])+grunt*lad[...,None]; pl=pl+((1-lad)*np.exp(-((dx-.22)**2+(dy+.34)**2)/.03)*.22)[...,None]*hx("#ffe8c8"); pl=pl*(1-.78*ch[...,None])+hx("#eef4ff")*.9*ch[...,None]*.86; pl=pl*(.04+1.0*sw**.8)[...,None]; pl=scr(pl,(np.exp(-(1-r2).clip(0)*R/30)*np.clip(sw*1.7+.12,0,1))[...,None]*hx("#6fc0ff")*.75)
jas=np.clip(.55+.5*(dx*.55-dy*.8),.06,1); dd=(r2-1).clip(0)*R; im=scr(im,((np.exp(-dd/13)*.75+np.exp(-dd/70)*.34)*jas)[...,None]*hx("#5fb4ff")); ks=gl((1-r2)*R,-1.2,1.2)[...,None]; im=im*(1-ks)+pl*ks
R2=58;dx,dy=(X-1610)/R2,(Y-300)/R2;r2=np.hypot(dx,dy);z=np.sqrt(np.clip(1-r2**2,0,1));sw=np.clip(.42*dx-.62*dy+.66*z,0,1);ks=gl((1-r2)*R2,-1,1)[...,None]; im=scr(im,np.exp(-(r2-1).clip(0)*R2/45)[...,None]*hx("#8a94e0")*.2); im=im*(1-ks)+ks*(hx("#dcdff0")*(.05+.85*sw*(.68+.6*szum(139,6,26,.6)))[...,None]); zap("13",im)
# 14-16: kule z rzeźbą, pierścienie i skały (właściciel 2026-12-25)
V=lambda a:a[...,None]
def kula(im,cx,cy,R,barwy,l,seed,otocz=.02,pasy=0,moc=1.3,atm=None,ch=.35):
    x=(X-cx)/R;y=(Y-cy)/R;r=np.hypot(x,y);z=np.sqrt(np.clip(1-r*r,0,1));l=np.array(l,float);l/=np.linalg.norm(l)
    rr=np.random.default_rng(seed);t=0;a=1;s=0
    for k in range(6):
        f=2.2*2**k;c=rr.random((40,40,40)).astype(np.float32);q=[((x+1.7)*(.35 if pasy else 1)*f),(y+1.9)*(2.2 if pasy else 1)*f,(z+1.3)*f*(.35 if pasy else 1)];t=t+a*map_coordinates(c,[np.where(r<1.02,v,0).ravel() for v in q],order=3,mode='grid-wrap').reshape(PH,PW);s+=a;a*=.5
    t=t/s;gy,gx=np.gradient(gaussian_filter(t,1.2));k=ch*R*S*(r<1);nx=x-gx*k;ny=y-gy*k;n=np.sqrt(nx*nx+ny*ny+z*z)+1e-6;d=np.clip((nx*l[0]+ny*l[1]+z*l[2])/n,0,1)
    u=gl(t,.3,.7);ps=np.linspace(0,1,len(barwy));k0=np.stack([np.interp(u,ps,[hx(b)[i] for b in barwy]) for i in(0,1,2)],-1);o=k0*(V(d)*moc+otocz);al=np.clip((1-r)*R*S+.5,0,1)
    if atm is not None:
        br=np.clip((x*l[0]+y*l[1])/(np.hypot(l[0],l[1])+1e-6)/np.maximum(r,1e-3)*.5+.5,0,1);A=V(br**1.6);o=o+hx(atm)*A*V(np.clip(r,0,1)**14)*1.1;im=im+hx(atm)*A*V(np.where(r>1,np.exp(-(r-1)*13),0))*.75
    return im*(1-V(al))+o*V(al)
def pierscien(im,cx,cy,R,r1,r2,plask,kat,barwy,moc=1,przod=None,seed=1,swiatlo=None):
    a=np.radians(kat);u=(X-cx)*np.cos(a)+(Y-cy)*np.sin(a);v=(-(X-cx)*np.sin(a)+(Y-cy)*np.cos(a))/plask;d=np.hypot(u,v)/R;g=np.random.default_rng(seed);p=gaussian_filter(g.random(900),2.5);p=(p-p.min())/(p.max()-p.min());t=np.interp(d,np.linspace(r1,r2,900),p)
    al=gl(d,r1,r1+.05)*(1-gl(d,r2-.08,r2))*(.2+.75*t)*moc;kula_=np.hypot(X-cx,Y-cy)<R;al=np.where(kula_&(v<0),0,al);k=np.stack([np.interp(t,(0,1),[hx(b)[i] for b in barwy]) for i in(0,1,2)],-1)
    if swiatlo is not None: k=k*swiatlo(u/R,v/R,d)
    return im*(1-V(np.clip(al,0,1)))+k*V(np.clip(al,0,1))
def skaly(im,ile,seed,gdzie,rmin,rmax,l,barwa,krawedz,moc=1):
    r=np.random.default_rng(seed);l=np.array(l,float);l/=np.linalg.norm(l);rs=np.sort(rmin*(rmax/rmin)**(r.random(ile)**3))
    for R in rs:
        cx,cy=gdzie(r);m=int(R*1.7)+2;x0,x1,y0,y1=[int(v) for v in(max(0,cx-m),min(W,cx+m),max(0,cy-m),min(H,cy+m))]
        if x1-x0<2 or y1-y0<2: continue
        ksz=(y1-y0,x1-x0);x0,x1,y0,y1=[int(v*S) for v in(x0,x1,y0,y1)];yy,xx=np.mgrid[y0:y1,x0:x1].astype(np.float32)/np.float32(S);x=(xx-cx)/R;y=(yy-cy)/R;k=r.random()*3.14;x,y=x*np.cos(k)+y*np.sin(k),(-x*np.sin(k)+y*np.cos(k))*r.uniform(1.15,1.7);lx,ly=l[0]*np.cos(k)+l[1]*np.sin(k),-l[0]*np.sin(k)+l[1]*np.cos(k)
        s=np.full(x.shape,9.);nx=np.zeros(x.shape);ny=nx.copy();nz=nx.copy()   # bryła ścięta losowymi płaszczyznami
        for _ in range(26):
            v=r.normal(size=3);v/=np.linalg.norm(v);v[2]=abs(v[2])+.02;h=(r.uniform(.72,1.0)-v[0]*x-v[1]*y)/v[2];b=h<s;s=np.where(b,h,s);nx=np.where(b,v[0],nx);ny=np.where(b,v[1],ny);nz=np.where(b,v[2],nz)
        al=np.clip(s*R*.9*S+.5,0,1)*(np.hypot(x,y)<1.5);d=np.clip(nx*lx+ny*ly+nz*l[2],0,1);r.random(ksz);o=hx(barwa)*V(.12+.5*nz)*.5+hx(krawedz)*V(d**1.4)*moc;im[y0:y1,x0:x1]=im[y0:y1,x0:x1]*(1-V(al))+o*V(al)
    return im
# 14 zaćmienie za planetą z pierścieniami
n=szum(201,7,3);m=szum(202,6,4);im=grad(['#0a1030','#120a2c','#2a0f3a','#1c0a2a'])+V(gl(n,.45,.75)*gl(Y/H,.25,.95))*hx('#8a2f8a')*.55+V(gl(m,.5,.8)*gl(X/W,.45,1))*hx('#2a3f9a')*.55+V(gl(m,.45,.8)*(1-gl(X/W,0,.5)))*hx('#7a2030')*.4
im=gwiazdy(im,3,1500);cx,cy,R=1500,360,190;sx,sy=1490,230;d=np.hypot(X-sx,Y-sy);kat=np.arctan2(Y-sy,X-sx);pr=sum(np.cos(kat*k+f)*a for k,f,a in((7,1,.5),(13,2,.3),(29,4,.25),(47,1,.2)));im=scr(im,V(np.exp(-d/230)*(1+.35*pr))*hx('#ff6a28')*1.1+V(np.exp(-d/110))*hx('#ffb060')*1.0+V(np.exp(-(d/75)**2))*hx('#fff0d0'))
sw=lambda u,v,d:V(.20+1.5*np.exp(-((u-.9)**2+(v+.0)**2)/1.1)+1.1*np.exp(-((u+1.3)**2+v**2)/.8))*np.array([1,.62,.36])
im=pierscien(im,cx,cy,R,1.35,2.75,.27,-7,('#4a2a24','#e0a070'),.95,seed=5,swiatlo=sw);im2=kula(im,cx,cy,R,('#2a1c18','#5e4634','#a08058'),(-.1,-.95,.12),6,.05,0,1.5,'#ff9a50',.9)
im=im2;im=pierscien(im,cx,cy,R,1.35,2.75,.27,-7,('#4a2a24','#e0a070'),.0,seed=5);f=((X-cx)*np.sin(np.radians(7))+(Y-cy)*np.cos(np.radians(7)))>0;im=np.where(V(f),pierscien(im,cx,cy,R,1.35,2.75,.27,-7,('#4a2a24','#e0a070'),.95,seed=5,swiatlo=sw),im)
im=kula(im,250,215,62,('#7a1c12','#d8482a','#ffa070'),(.75,.1,.6),8,.03,0,1.3,'#ff7a50',.8);im=kula(im,1795,640,36,('#5a4a18','#b09038','#e8d080'),(-.7,-.5,.5),9,.03,0,1.2,None,.7)
im=skaly(im,150,4,lambda r:(r.normal(430,270),H+30-abs(r.normal(0,1))*95),9,92,(.6,-.75,.25),'#3c3450','#c07858',.6);im=skaly(im,14,11,lambda r:(r.uniform(900,1850),r.uniform(820,1000)),6,38,(.1,-.9,.3),'#5a5068','#e09a80',.75);zap('14',im)
# 15 złota eksplozja z asteroidami
k=np.radians(33);sx,sy=520,250;u=(X-sx)*np.cos(k)+(Y-sy)*np.sin(k);v=-(X-sx)*np.sin(k)+(Y-sy)*np.cos(k);n=szum(211,8,4,.6);m=szum(212,7,7,.6);v2=v+(n-.5)*420;d=np.hypot(X-sx,Y-sy)
g=np.exp(-(v2/170)**2)*(.35+.65*np.exp(-np.abs(u)/900));c=gl(m,.42,.66);im=grad(['#0c0f0c','#080a0a','#0a0806','#040404'])+V(gl(n,.45,.75)*np.exp(-(v/520)**2))*hx('#5a5a40')*.55+V(g*(.25+.95*c))*hx('#d07a18')*1.1+V(np.exp(-(v2/70)**2)*np.exp(-np.abs(u)/620)*(.3+c))*hx('#ffd070')*.95
im=im*V(1-.75*gl(szum(213,7,6,.6),.52,.7)*np.exp(-((v-150)/190)**2));kat=np.arctan2(Y-sy,X-sx);pr=sum(np.cos(kat*a+f)*b for a,f,b in((9,1,.4),(17,3,.3),(41,5,.25)));im=scr(im,V(np.exp(-d/210)*(1+.4*pr))*hx('#ffb040')+V(np.exp(-(d/85)**2))*hx('#fff4d0'))
im=gwiazdy(im,13,900);gd=lambda r:(lambda a,b:(sx+a*np.cos(k)-b*np.sin(k),sy+a*np.sin(k)+b*np.cos(k)))(r.uniform(-500,1500),r.normal(90,150))
im=skaly(im,520,14,gd,2.2,15,(-.5,-.8,.15),'#2a2018','#ffb050',.9);im=skaly(im,26,15,gd,18,62,(-.55,-.75,.2),'#3a2e22','#ffc070',.85)
im=kula(im,1470,380,215,('#17140f','#3a3020','#7a6440'),(-.75,-.35,-.02),16,.03,0,2.0,'#ffc060',1.1);im=skaly(im,60,19,lambda r:(r.uniform(1050,1900),r.uniform(560,900)),3,26,(-.7,-.6,.15),'#2a2018','#ffb050',.85);zap('15',im)
# 16 obcy świat pod wielką planetą
n=szum(221,7,4);im=grad(['#04101c','#061826','#051420','#0a2a30'])+V(gl(Y/H,.35,.8)**2)*hx('#0f8a90')*.6;k=np.radians(-38);v=-(X-1500)*np.sin(k)+(Y-420)*np.cos(k);im=im+V(np.exp(-((v+(n-.5)*240)/70)**2)*gl(szum(222,7,9,.6),.4,.75))*hx('#3a78c0')*.8*V(gl(X/W,.45,.8));im=gwiazdy(im,23,1500)
im=kula(im,960,430,365,('#0a1620','#1c3a4a','#3f6f80','#8a7a5c'),(-.85,-.42,.1),26,.05,0,1.15,'#38c8ff',.8)
rd=np.hypot(X-960,Y-430)/365;a1=np.abs(szum(223,6,7,.6)-.5);pas=np.exp(-(a1/.022)**2)*gl(szum(224,4,5),.46,.62);noc=gl((X-960)*.85+(Y-430)*.42,-60,140)*(rd<.96);g=np.random.default_rng(27);l0=(g.random((H,W))>.90)*g.random((H,W))**3;l=np.zeros((PH,PW));l[np.ix_((np.arange(H)*S).astype(int),(np.arange(W)*S).astype(int))]=l0;l*=pas*noc
im=im+V(gaussian_filter(l,1.0)*5*(1/.8)**2)*hx('#ffb060')+V(gaussian_filter(pas*noc,10*S))*hx('#ff6a20')*.55
im=scr(im,V(np.exp(-np.hypot(X-20,Y-110)/150))*hx('#ff9a50'))
for cx,cy,R,b,l0,sd,pk in((300,190,125,('#1c1a1c','#5a4a40','#9a7a60'),(-.85,-.25,.2),31,-24),(1650,190,82,('#103048','#2f7a90','#c0a878'),(-.7,-.4,.4),32,-30)):
    sw=lambda u,v,d:V(.35+.65*gl(-u,-1.5,1.5));P0=dict(moc=.85,seed=sd,swiatlo=sw);im=pierscien(im,cx,cy,R,1.35,2.2,.2,pk,('#4a4038','#e0c8a8'),**P0);a=np.radians(pk);f=(-(X-cx)*np.sin(a)+(Y-cy)*np.cos(a))>0;im=kula(im,cx,cy,R,b,l0,sd,.03,1,1.3,'#50b8e0',.4);im=np.where(V(f),pierscien(im,cx,cy,R,1.35,2.2,.2,pk,('#4a4038','#e0c8a8'),**P0),im)
im=kula(im,130,400,40,('#1a2a34','#4a6a78'),(-.8,-.3,.3),35);im=kula(im,1530,770,24,('#3a3a34','#a09a80'),(-.7,-.4,.4),36);im=kula(im,1745,560,30,('#1a2a34','#5a8088'),(-.7,-.4,.4),37)
im=scr(im,V(np.exp(-((Y-850)/85)**2))*hx('#28c8c8')*.5)
x=np.arange(PW)/S;tex=szum(228,8,14,.62);tx=szum(229,6,30,.6,.35)
def linia(seed,baza,g=.52):
    r=np.random.default_rng(seed);o=np.zeros(PW);a=1;s=0
    for k in range(8): m=int(baza*2**k)+2;p=r.random(m);t=np.linspace(0,m-1.001,PW);i=t.astype(int);f=t-i;f=f*f*(3-2*f);v=p[i]*(1-f)+p[np.minimum(i+1,m-1)]*f;o+=a*(1-np.abs(2*v-1));s+=a;a*=g
    return o/s
boki=np.clip(np.abs(x-960)/960,0,1);boki=np.clip((boki-.38)/.4,0,1);boki=boki*boki*(3-2*boki)
n0=11
for k in range(n0):
    t=k/(n0-1);l=linia(50+k,5-2.2*t);ig=np.clip((linia(80+k,9-3*t,.45)-.60)/.28,0,1)**1.5;wys=(26+34*t)*l+boki*(l**2*(60+110*np.sin(t*2.6))+ig*(60+150*np.sin(t*2.8)));gr=868+150*t**1.6-wys+18
    al=np.clip(Y-gr[None,:],0,1);gl_=(Y-gr[None,:]);rel=np.roll(tex,int(k*173*S),1);gy,gx=[g_*S for g_ in np.gradient(gaussian_filter(rel,1.3))];nach=gaussian_filter(np.gradient(gr),3*S)*S;s=np.clip(.30+nach[None,:]*-.35*np.exp(-gl_/70)+(gx*-40-gy*34)*(.5+t),0,1.3)
    baz=hx('#0c1214')*(1-t)+hx('#0a0808')*t;sw_=hx('#b06a3a')*(.35+.65*t);o=baz*V(.6+.8*rel)+sw_*V(s**1.3*(.22+.42*t)*np.clip(.45+gl_/260,0,1.2));mg=(1-t)**1.6*.88;o=o*(1-mg)+hx('#1f8a92')*mg*V(.75+.25*np.exp(-gl_/60));im=im*(1-V(al))+o*V(al)
zap('16',im)
