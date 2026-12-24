import numpy as np,wave,sys
ST=[7,8,9,10,11,12,13,14,16,17,19,21,23,25,28,31,34,37,41,45,50,55,60,66,73,80,88,97,107,118,130,143,157,173,190,209,230,253,279,307,337,371,408,449,494,544,598,658,724,796,876,963,1060,1166,1282,1411,1552,1707,1878,2066,2272,2499,2749,3024,3327,3660,4026,4428,4871,5358,5894,6484,7132,7845,8630,9493,10442,11487,12635,13899,15289,16818,18500,20350,22385,24623,27086,29794,32767]
IX=[-1,-1,-1,-1,2,4,6,8]
def kod(x,p=0,i=0):
    o=[];r=[]
    for s in x:
        s=int(s);d=s-p;n=0;st=ST[i]
        if d<0:n=8;d=-d
        v=st>>3
        if d>=st:n|=4;d-=st;v+=st
        if d>=st>>1:n|=2;d-=st>>1;v+=st>>1
        if d>=st>>2:n|=1;v+=st>>2
        p=max(-32768,min(32767,p-v if n&8 else p+v));i=max(0,min(88,i+IX[n&7]));o.append(n);r.append(p)
    return o,np.array(r),p,i
n=sys.argv[1];w=wave.open(n+'.wav');a=np.frombuffer(w.readframes(w.getnframes()),'<i2').reshape(-1,2).astype(float).T
SR2=int(sys.argv[2]);N=a.shape[1];STROJ=432;M=round(N/w.getframerate()*SR2*440/STROJ/2)*2;out=[]
for ch in a: F=np.fft.rfft(ch)[:M//2+1];F[-1]=0;out.append(np.fft.irfft(F,M)*M/N)
# srodek i bok osobno: bok cichy, wiec drobniejszy krok; petla kodowana od drugiego okrazenia nie jest potrzebna
L,R=out;k=1.0;z=[np.round((L+R)/2),np.round((L-R)/2)];st=[kod(v[-20000:])[2:] for v in z];kk=[kod(v,*q) for v,q in zip(z,st)]
l,r=kk[0][1]+kk[1][1],kk[0][1]-kk[1][1]
e=np.concatenate([l-L,r-R]);s=np.concatenate([L,R]);print(n,'odstep szumu',round(10*np.log10(np.sum(s**2)/np.sum(e**2)),1),'dB; szum',round(20*np.log10(np.sqrt(np.mean(e**2))/32768),1),'dBFS')
import struct
b=bytearray()
for p,i in st: b+=struct.pack('<hh',p,i)
for q in kk: 
    t=np.array(q[0],np.uint8);b+=(t[0::2]|(t[1::2]<<4)).tobytes()
open(n+'.adp','wb').write(b);w=wave.open(n+'-po.wav','wb');w.setnchannels(2);w.setsampwidth(2);w.setframerate(SR2);w.writeframes(np.clip(np.array([l,r]).T,-32768,32767).astype('<i2').tobytes());w.close();print(len(b),st,'szew',abs(l[0]-l[-1]),'typowo',np.percentile(np.abs(np.diff(l)),99))
