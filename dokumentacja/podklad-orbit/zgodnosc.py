# Czy dźwięki kręgów (velivo-orbit/dzwieki, nuty D E F# A H) zgadzają się z podkładami. Dla każdego utworu: energia na nutach dźwięków minus energia o półton obok (tam słychać zgrzyt),
# w oknach 4 s, dla przesunięcia o s półtonów. Więcej = lepiej. W programie używane są tylko 0 i -2 (Podklad._tony): małe przesunięcie nie zmienia charakteru dźwięku.
import numpy as np,struct,glob,os
ST=eval(open('pakuj-adp.py').read().split('ST=')[1].split('\n')[0]);IX=[-1,-1,-1,-1,2,4,6,8]
def odk(p):
    b=open(p,'rb').read();n=len(b)-8;o=[]
    for c in range(2):
        v,i=struct.unpack_from('<hh',b,c*4);r=[]
        for y in b[8+c*n//2:8+(c+1)*n//2]:
            for q in(y&15,y>>4):
                s=ST[i];e=(s>>3)+(s if q&4 else 0)+(s>>1 if q&2 else 0)+(s>>2 if q&1 else 0);v=max(-32768,min(32767,v-e if q&8 else v+e));i=max(0,min(88,i+IX[q&7]));r.append(v)
        o.append(np.array(r,float)/32768)
    return np.array([o[0]+o[1],o[0]-o[1]])
E={2:1,4:1,6:1,9:1.3,11:.8}
for p in sorted(glob.glob('../../velivo-orbit/podklad/*.adp')):
    if 'alarm' in p: continue
    m=odk(p).mean(0);C=[]
    for i in range(0,len(m)-48000,96000):
        y=m[i:i+96000];S=np.abs(np.fft.rfft(y*np.hanning(len(y)),1<<18))**2;F=np.fft.rfftfreq(1<<18,1/24000);o=(F>100)&(F<2500);c=np.zeros(12);np.add.at(c,np.round(69+12*np.log2(F[o]/440)).astype(int)%12,np.sqrt(S[o]*F[o]));C.append(c/c.sum())
    C=np.array(C);w={s:sum(g*(C[:,(k+s)%12]-C[:,(k+s+1)%12]-C[:,(k+s-1)%12]) for k,g in E.items()).mean() for s in range(-5,7)}
    print('%-12s'%os.path.basename(p)[:-4],'bez zmian %.2f, ton niżej %.2f'%(w[0],w[-2]))
