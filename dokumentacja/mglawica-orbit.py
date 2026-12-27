# Żywa mgławica Velivo Orbit: tla/18.jpg i 18j.jpg (mgławica 2880x1620), mglawica/gwiazdy.png (kafel gwiazd, które lecą ku patrzącemu) i mglawica/szum.png (falowanie gazu i migotanie). Potrzebne: numpy, opencv. Użycie: python mglawica-orbit.py <folder velivo-orbit>. Ruch liczy mglawica-orbit.hlsl
import sys,numpy as np,cv2
W,H=2880,1620;Y,X=np.mgrid[0:H,0:W].astype('f4');U=X/W*1.78;Vv=Y/H
hx=lambda s:np.array([int(s[i:i+2],16)/255 for i in(1,3,5)],'f4')**2.2
def fbm(seed,b=4,o=7,g=.55,grz=False):
    r=np.random.default_rng(seed);s=np.zeros((H,W),'f4');a=1;t=0
    for k in range(o):
        n=b*2**k;p=r.random((int(n)+4,int(n*1.78)+4)).astype('f4');q=cv2.resize(p,(W+0,H+0),interpolation=cv2.INTER_CUBIC)
        if grz:q=1-np.abs(2*q-1)
        s+=a*q;t+=a;a*=g
    return s/t
def warp(im,dx,dy):return cv2.remap(im,X+dx,Y+dy,cv2.INTER_LINEAR,borderMode=cv2.BORDER_REFLECT)
gl=lambda x,a,b:(lambda t:t*t*(3-2*t))(np.clip((x-a)/(b-a),0,1))
w1,w2=(fbm(1,3,7)-.5)*420,(fbm(2,3,7)-.5)*420
A=warp(fbm(3,3,8),w1,w2);B=warp(fbm(4,3,8,.6,True),w1*1.2,w2*1.2);C=warp(fbm(5,5,8,.62,True),w2*.8,w1*.8);D=warp(fbm(6,2,7),-w2,w1)
def plama(x,y,rx,ry,k=0,p=1.):
    k=np.radians(k);u=(U-x)*np.cos(k)+(Vv-y)*np.sin(k);v=-(U-x)*np.sin(k)+(Vv-y)*np.cos(k);u=u+(w1/420)*.16;v=v+(w2/420)*.16;return np.exp(-((u/rx)**2+(v/ry)**2)**p)
S_=lambda x,a,b,p:np.clip((x-a)/(b-a),0,1.3)**p;wl=S_(B,.42,.86,2.6)*(.35+.65*C/C.max());wc=S_(C,.42,.84,3.);ch=S_(A,.33,.7,1.8);im=np.zeros((H,W,3),'f4')+hx('#05060f')
def d(m,k,s=1.):
    global im;im=im+m[...,None]*hx(k)*s
d(plama(.9,.5,1.1,.62)*(.25+.75*ch),'#141b5c',.8);d(plama(1.55,.35,.45,.6)*(.2+.8*gl(D,.35,.7)),'#0b4a58',.75)
m=plama(.62,.36,.42,.26,18);d(m*ch,'#2438e0',.75);d(m*wl*ch,'#4a66ff',1.5);d(m*wc*wl,'#8a9cff',1.6)
m=plama(.2,.2,.3,.2,-28);d(m*ch,'#7a1fb4',.8);d(m*wl,'#d63ce0',1.15);d(m*wc*wl,'#ff8ae0',1.3)
m=plama(1.02,.62,.17,.4,8);d(m*wl,'#2a52f0',.9);d(m*wc*ch,'#5f8cff',.8)
m=plama(1.5,.52,.2,.2);d(m*ch,'#1f6ae0',.75);d(m*wl,'#46a8ff',1.)
m=plama(1.42,.14,.3,.2);d(m*ch,'#0f7f94',.7);d(m*wl,'#38d8e0',.8)
im*=((1-.8*gl(D,.47,.72)*gl(A,.38,.62))*(.5+.5*gl(1-Vv,.05,.6)))[...,None]    # ciemne obłoki pyłu
def swiatlo(x,y,r,k,s,k2='#ffffff'):
    q=np.hypot(U-x+w1/420*.03,Vv-y+w2/420*.03)/r;d(np.exp(-q*1.5)*(.45+.8*C),k,s*1.1);d(np.exp(-q*4.5)*(.5+.8*C),k2,s*.8);q=np.hypot(U-x,Vv-y)/r;d(np.exp(-(q*14)**2),'#ffffff',3)
swiatlo(1.05,.74,.085,'#2a5cff',2.2,'#7fffd8');swiatlo(.6,.33,.05,'#4a62ff',1.6,'#ffe9ff');swiatlo(.8,.16,.05,'#4a7cff',1.3,'#d8ecff');swiatlo(.56,.52,.035,'#a048ff',1.5,'#ffc8a0')
# mała galaktyka spiralna
x,y=(U-1.42),(Vv-.15);k=.5;u=x*np.cos(k)+y*np.sin(k);v=(-x*np.sin(k)+y*np.cos(k))/.62;r=np.hypot(u,v)/.075;t=np.arctan2(v,u);ra=.5+.5*np.cos(2*t-4.2*np.log(r+.12));e=np.exp(-r*1.15);d(e*(.25+1.1*ra**2)*(.6+.6*C),'#28d8ec',2.1);d(np.exp(-r*6),'#d8ffff',1.5)
r=np.random.default_rng(9)
def gwiazda(o,x,y,s,j,k,prom=0):
    R=int(s*7+3) if not prom else int(prom);x0,x1,y0,y1=int(x)-R,int(x)+R+1,int(y)-R,int(y)+R+1
    if x0<0 or y0<0 or x1>o.shape[1] or y1>o.shape[0]:return
    yy,xx=np.mgrid[y0:y1,x0:x1];a,b=xx-x,yy-y;q=np.hypot(a,b);m=np.exp(-(q/s)**2)*1.3+.16*np.exp(-q/(s*1.9))
    if prom:kr=np.clip(1-q/R,0,1)**2;m=m+.55*(np.exp(-(a/(s*.4))**2)+np.exp(-(b/(s*.4))**2))*kr
    o[y0:y1,x0:x1]+=(m*np.clip(1-(q/R)**2,0,1)**2)[...,None]*j*k    # poświata gaśnie do zera w kole, inaczej widać kwadrat
kol=[hx(c) for c in('#ffffff','#f2f5ff','#c4d4ff','#ffffff','#ffdcc0','#dcc8ff')]
# gwiazdy dalekie w samej mgławicy
for _ in range(5200):gwiazda(im,r.uniform(0,W),r.uniform(0,H),r.uniform(.7,1.15),r.power(.35)*.8,kol[r.integers(6)])
for _ in range(420):gwiazda(im,r.uniform(0,W),r.uniform(0,H),r.uniform(.9,1.6),.3+r.random()**3,kol[r.integers(6)])
for _ in range(7):gwiazda(im,r.uniform(0,W),r.uniform(0,H),r.uniform(1.8,2.5),1.3,kol[r.integers(6)],r.uniform(22,36))
def ton(z):z=np.maximum(z,0);return (1-np.exp(-z*1.55))**(1/2.2)
def jasne(a):    # jak w tla-orbit.py
    m=a.max(2);n=a.min(2);lo=np.percentile(m,5);hi=max(np.percentile(m,99),lo+.3);k=np.clip((m-n)/np.maximum(m,1e-3)*1.6,0,1)[...,None]
    barwa=(1-(1-a/np.maximum(m,1e-3)[...,None])*1.15)*.88*k+np.array([.60,.52,.93])*(1-k);s=(np.clip((m-lo)/(hi-lo),0,1)**.75*.7+.04)[...,None];g=np.clip((n-.5)/.3,0,1)[...,None]
    return (np.array([.84,.845,.945])*(1-s)+barwa*s)*(1-g)+g
P=sys.argv[1]+'/'
def zap(n,o,j):cv2.imwrite(P+n,((o[...,::-1]+(np.random.default_rng(9).random(o.shape)-.5)/255)*255+.5).clip(0,255).astype('u1'),[cv2.IMWRITE_JPEG_QUALITY,j])
t=ton(im);zap('tla/18.jpg',t,90);zap('tla/18j.jpg',jasne(t),86)
g=np.zeros((1080,1920,3),'f4')
for _ in range(190):gwiazda(g,r.uniform(14,1906),r.uniform(14,1066),r.uniform(.85,1.4),.2+1.1*r.random()**3.5,kol[r.integers(6)])
for _ in range(3):gwiazda(g,r.uniform(60,1860),r.uniform(60,1020),r.uniform(1.8,2.5),1.4,kol[r.integers(6)],r.uniform(24,40))
cv2.imwrite(P+'mglawica/gwiazdy.png',(ton(g)[...,::-1]*255+.5).astype('u1'),[cv2.IMWRITE_PNG_COMPRESSION,9])    # bez strat: JPG zostawiał kwadraty wokół gwiazd
# szum bez szwu: trzy niezależne odmiany z fal o małej częstości
n=np.random.default_rng(3);yy,xx=np.mgrid[0:128,0:128]/128*2*np.pi;s=np.zeros((128,128,3))
for k in range(3):
    for a in range(-3,4):
        for b in range(-3,4):
            f=np.hypot(a,b)
            if 0<f<=3.2:s[...,k]+=np.cos(a*xx+b*yy+n.uniform(0,6.28))*n.normal()/f
s=(s-s.min((0,1)))/(np.ptp(s,(0,1)));cv2.imwrite(P+'mglawica/szum.png',(s*255+.5).astype('u1'))
