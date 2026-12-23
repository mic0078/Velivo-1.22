import numpy as np, wave
SR=44100;L=48;N=SR*L;t=np.arange(N)/SR
rg=np.random.default_rng(3)
q=lambda f:round(f*L)/L          # czestotliwosc calkowita w petli = brak szwu
def lfo(k,f=0): return .5+.5*np.sin(2*np.pi*k*t/L+f)
def okno(a,b,x):                 # obwiednia kolista: srodek a [s], szerokosc b
    d=(t-a+L/2)%L-L/2; return np.where(np.abs(d)<b,.5+.5*np.cos(np.pi*d/b),0)**x
def szum(lo,hi):
    F=np.fft.rfftfreq(N,1/SR);S=(rg.normal(size=len(F))+1j*rg.normal(size=len(F)));S*=np.exp(-.5*((np.log(np.maximum(F,1))-np.log(np.sqrt(lo*hi)))/(np.log(hi/lo)/2.4))**2)/np.sqrt(np.maximum(F,20)); x=np.fft.irfft(S,N);return x/np.std(x)
def pogl(x,T=5.5,mok=.5,hi=5200):
    o=[]
    for ch in range(2):
        n=int(T*1.4*SR);h=rg.normal(size=n)*np.exp(-6.9*np.arange(n)/SR/T);h[:int(.02*SR)]*=np.linspace(0,1,int(.02*SR));H=np.fft.rfft(h,N);F=np.fft.rfftfreq(N,1/SR);H*=1/(1+(F/hi)**2)*(F/(F+140));H/=np.sqrt(np.sum(np.fft.irfft(H,N)**2));o.append(np.fft.irfft(np.fft.rfft(x[ch])*H,N))
    return np.array([(1-mok)*x[c]+mok*o[c] for c in range(2)])
def glos(f,n=6,sp=1.4,am=None,det=.35):
    o=np.zeros((2,N))
    for c in range(2):
        for d in(-1,0,1):
            for k in range(1,n+1):
                ff=q(f*k+d*det*(1+.4*c)*k**.5); a=k**-sp*(.7+.3*lfo(1+(k+d)%4,k*1.3+c)); o[c]+=a*np.sin(2*np.pi*ff*t+rg.random()*6.28)
    return o/3*(1 if am is None else am)
def midi(m): return 440*2**((m-69)/12)
def zapis(n,x,cel=-23.):
    x=x-np.mean(x,axis=1,keepdims=True); r=np.sqrt(np.mean(x**2)); x=x*10**(cel/20)/r; p=np.max(np.abs(x)); x=np.tanh(x*1.0) if p>.7 else x
    w=wave.open(n+'.wav','wb');w.setnchannels(2);w.setsampwidth(2);w.setframerate(SR);w.writeframes((np.clip(x.T,-1,1)*32767).astype('<i2').tobytes());w.close(); print(n,'szczyt',round(20*np.log10(np.max(np.abs(x))),1),'szew',round(float(np.max(np.abs(x[:,0]-x[:,-1]))),4),'typowy skok',round(float(np.percentile(np.abs(np.diff(x[0])),99)),4))
# 1 Dryf: cztery akordy przenikaja sie powoli
x=np.zeros((2,N));ak=[[38,50,57,62,64,69],[43,50,55,59,66,69],[35,47,54,62,66,69],[40,52,55,59,62,71]]
for i,a in enumerate(ak):
    e=okno(i*12+6,11.5,1.1)
    for j,m in enumerate(a): x+=glos(midi(m),5,1.7,e*(1.1 if j==0 else .55 if j<3 else .36))
x+=np.array([szum(300,1400)*.035*(.4+.6*lfo(2)),szum(300,1400)*.035*(.4+.6*lfo(2,2))]);zapis('1-dryf',pogl(x,6,.6))
# 2 Glebia: niski ton, wolno wedrujace alikwoty, daleki powiew
x=glos(midi(33),9,1.25,.9)+glos(midi(40),7,1.4,.45)
for k,m in enumerate((57,64,69,71,76)): x+=glos(midi(m),2,2.2,.26*lfo(1+k%3,k*1.9)**3)
v=np.array([szum(180,700),szum(180,700)])*.16; x+=v*np.array([.25+.75*lfo(2,.5)**2,.25+.75*lfo(2,1.6)**2]);zapis('2-glebia',pogl(x,7,.55,3800),-22.5)
# 3 Gwiezdny pyl: rzadkie miekkie dzwoneczki nad cieplym tlem
x=glos(midi(45),5,1.8,.5)+glos(midi(52),4,1.9,.34)+glos(midi(57),4,1.9,.26*lfo(1))+glos(midi(61),3,2.1,.2*lfo(2,1))
nuty=[69,73,76,78,81,85,88];z=np.zeros((2,N));cz=0.6
while cz<L-.3:
    m=nuty[rg.integers(0,7)];f=midi(m);d=((t-cz)%L);p=rg.random()*.7+.15;g=.35+.5*rg.random();e=np.minimum(d/.012,1)
    s=e*(np.sin(2*np.pi*f*d)*np.exp(-d/1.9)+.32*np.sin(2*np.pi*f*2.0*d)*np.exp(-d/1.0)+.1*np.sin(2*np.pi*f*3.01*d)*np.exp(-d/.5));s*=np.where(d<16,1,0);z+=np.array([s*np.sqrt(1-p),s*np.sqrt(p)])*g*.42;cz+=rg.choice([1.4,2.1,2.8,3.6])
zapis('3-gwiezdny-pyl',pogl(x,5,.5)+pogl(z,6.5,.72,6500),-24)
