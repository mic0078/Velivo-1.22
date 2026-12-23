import numpy as np, wave
SR=44100;L=64;N=SR*L;t=np.arange(N)/SR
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
