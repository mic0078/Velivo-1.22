# Tło Velivo Orbit „Prawdziwy kosmos” (17.jpg i jasne 17j.jpg). Potrzebne: numpy, scipy, pillow. Użycie: python tlo-gwiazdy-orbit.py <folder>
import numpy as np,sys
from scipy.ndimage import gaussian_filter as gf,spline_filter,map_coordinates as mc,zoom
from PIL import Image
W,H=3840,2160;rng=np.random.default_rng(11)
def fbm(f,o,g=.55,s=0):
    r=np.random.default_rng(s);a=1;q=0;n=0
    for i in range(o):
        k=f*2**i;t=r.standard_normal((int(k*9/16)+4,k+4)).astype('f4');z=zoom(t,(H/(t.shape[0]-3),W/(t.shape[1]-3)),order=3)[:H,:W];z=np.pad(z,((0,H-z.shape[0]),(0,W-z.shape[1])),mode='edge') if z.shape!=(H,W) else z;q=q+a*z;n+=a*a;a*=g
    return q/np.sqrt(n)
Y,X=np.mgrid[0:H,0:W].astype('f4');x=(X-W/2)/H;y=(Y-H/2)/H
a=np.radians(-32);u=x*np.cos(a)+y*np.sin(a);v=-x*np.sin(a)+y*np.cos(a)-.06
w=fbm(4,5,.5,1);pas=np.exp(-((v+.05*w)/.15)**2)*(.75+.25*np.exp(-(u/.6)**2));ch=fbm(7,7,.62,2);pyl=np.clip(fbm(9,7,.62,3)*.9+1.1*np.exp(-((v+.03*w)/.05)**2)-.35,0,1.6)
dm=pas*np.clip(.55+.4*ch,0,2)*np.exp(-1.5*pyl)
im=np.zeros((H,W,3),'f4')+np.array([.0002,.00025,.0006],'f4')
im+=dm[...,None]*np.array([.0120,.0112,.0130],'f4')+(dm**2)[...,None]*np.array([.0085,.0068,.0062],'f4')
# gwiazdy: im jaśniejsze, tym rzadsze; w paśmie gęściej; barwy od niebieskich po pomarańczowe
def kol(t): k=np.array([[0,1,.72,.48],[.3,1,.88,.72],[.55,1,.98,.95],[.8,.80,.88,1],[1,.62,.75,1]]);return np.stack([np.interp(t,k[:,0],k[:,i]) for i in(1,2,3)],-1)
def gw(n,naj,pot,r,gest):
    px=rng.random(n*4)*W;py=rng.random(n*4)*H;p=1-gest+gest*np.clip(dm[py.astype(int),px.astype(int)]*1.5,0,1);o=rng.random(n*4)<p;px,py=px[o][:n],py[o][:n];j=naj*(rng.random(len(px))**pot);c=kol(np.clip(rng.normal(.58,.2,len(px)),0,1))*j[:,None];w_=np.zeros((H,W,3),'f4');ix,iy=px.astype(int),py.astype(int);fx,fy=px-ix,py-iy
    for dx,dy,q in((0,0,(1-fx)*(1-fy)),(1,0,fx*(1-fy)),(0,1,(1-fx)*fy),(1,1,fx*fy)): np.add.at(w_,(np.minimum(iy+dy,H-1),np.minimum(ix+dx,W-1)),c*q[:,None])
    return np.dstack([gf(w_[...,i],r) for i in range(3)])*2*np.pi*r*r
im+=gw(60000,.13,2.6,.75,.95);im+=gw(7000,.5,2.6,.85,.6);im+=gw(650,1.3,1.7,1.15,.2)
s=np.zeros((H,W,3),'f4')
for i in range(17):
    cx,cy,j=rng.random()*W,rng.random()*H,.9+1.7*rng.random()**2;R=70;x0,x1,y0,y1=int(max(0,cx-R)),int(min(W,cx+R)),int(max(0,cy-R)),int(min(H,cy+R));d=np.hypot(X[y0:y1,x0:x1]-cx,Y[y0:y1,x0:x1]-cy);z=np.exp(-(d/2.1)**2)*1.6+.09*np.exp(-d/5)+.010*np.exp(-d/14);s[y0:y1,x0:x1]+=(z*j)[...,None]*(kol(np.clip(rng.normal(.65,.22),0,1))*.6+.4)
im+=s;im=1-np.exp(-im*1.25);im=np.clip(im,0,1)**(1/2.2)*1.0
def zapisz(o,n): Image.fromarray(np.clip(o*255+rng.normal(0,.5,o.shape),0,255).astype('u1')).resize((2880,1620),Image.LANCZOS).save(sys.argv[1]+'/'+n,quality=88)
zapisz(im,'17.jpg')
# jasne: to samo niebo w dzień, gwiazdy fioletowe na barwach jasnego Velivo
t=np.clip((X/W+Y/H)/2,0,1)[...,None];tl=np.where(t<.6,np.array([221,234,251])+(np.array([236,226,250])-np.array([221,234,251]))*t/.6,np.array([236,226,250])+(np.array([220,243,232])-np.array([236,226,250]))*(t-.6)/.4)/255;l=np.clip(im.mean(-1,keepdims=True)*1.15,0,1);zapisz(tl*(1-l)+np.array([.44,.36,.80])*l,'17j.jpg')
