import sys
exec(open('baza.py').read())
co=sys.argv[1]; rg=np.random.default_rng(12 if co=='4' else 21)
def fort(m,g,poz):
    """filcowy fortepian: niestrojone struny, nieharmoniczne alikwoty, szybki i wolny zanik, miekki mlotek"""
    f0=midi(m);B=1.2e-4*2**((m-60)/9.);n=int(SR*min(17,14*2**((62-m)/22)));d=np.arange(n)/SR;o=np.zeros((2,n));T0=5.2*2**((62-m)/17)
    for k in range(1,15):
        f=f0*k*np.sqrt(1+B*k*k)
        if f>7000: break
        a=abs(np.sin(np.pi*k*.118))*k**-1.05*np.exp(-f/(620+900*g)); T=T0/(1+.32*(k-1)+(f/3800)**1.4)
        for s,r in((-.32,.36),(0,.34),(.27,.3)):
            w=a*r*(.72*np.exp(-d/(T*.28))+.42*np.exp(-d/T)); ph=rg.random()*.5; fala=np.sin(2*np.pi*(f*(1+s*.00055))*d+ph)*w; p=np.clip(poz+s*.22,0,1); o[0]+=fala*np.sqrt(1-p); o[1]+=fala*np.sqrt(p)
    at=np.minimum(d/(.006+.006*(1-g)),1);o*=at*at*(3-2*at); st=rg.normal(size=int(.09*SR)); F=np.fft.rfftfreq(len(st),1/SR); st=np.fft.irfft(np.fft.rfft(st)*np.exp(-((F-170)/170)**2),len(st))*np.exp(-np.arange(len(st))/SR/.018); o[:,:len(st)]+=st*.05*g/np.max(np.abs(st)); kon=int(.4*SR);o[:,-kon:]*=np.linspace(1,0,kon)**2
    return o*g
def graj(l):
    z=np.zeros((2,N))
    for cz,m,g in l:
        o=fort(m,g,.5+(m-66)/70); i=int((cz%L)*SR); j=(i+np.arange(o.shape[1]))%N; z[:,j]+=o
    return z
if co=='4':   # pojedyncze dzwieki, duzo oddechu
    x=glos(midi(38),5,1.8,.55)+glos(midi(45),4,1.9,.4)+glos(midi(54),3,2,.2*lfo(1))+glos(midi(57),3,2,.2*lfo(2,1.2)); x+=np.array([szum(250,1100)*.03*(.4+.6*lfo(2)),szum(250,1100)*.03*(.4+.6*lfo(2,2))])
    l=[(1,69,.5),(3.2,74,.42),(5.4,78,.4),(10,76,.46),(12.1,69,.36),(17,66,.48),(19.2,73,.42),(21.4,78,.36),(26,74,.44),(33,71,.48),(35.2,78,.4),(37.4,81,.34),(42,76,.44),(44.2,74,.38),(49,69,.48),(51.3,66,.38),(56,73,.4),(58.3,74,.34)]
    l+=[(1,50,.3),(17,47,.3),(33,43,.32),(49,45,.3)]; pad,pf,nm=.5,1,'4-samotne-dzwieki'
else:         # miekkie lamane akordy
    x=np.zeros((2,N)); ak=[(36,55,59,64,71),(45,52,60,64,67),(41,53,57,64,69),(43,50,59,62,69)]
    for i,a in enumerate(ak):
        e=okno(i*16+8,14.5,1.1)
        for j,m in enumerate(a[:4]): x+=glos(midi(m),4,1.9,e*(.9 if j==0 else .4))
    l=[]; mel=[(76,74),(72,71),(72,76),(74,67)]
    for i,a in enumerate(ak):
        t0=i*16+.6
        for j,m in enumerate(a): l.append((t0+j*.42+rg.random()*.03,m,.42-.02*j))
        l.append((t0+4.2,mel[i][0],.42)); l.append((t0+6.4,mel[i][1],.34))
        for j,m in enumerate(a[1:4]): l.append((t0+9+j*.55+rg.random()*.04,m+(12 if j==0 else 0),.3))
    pad,pf,nm=.4,1,'5-miekkie-akordy'
z=graj(l); x=pogl(x,6.5,.6); x/=np.sqrt(np.mean(x**2)); z=pogl(z,5.5,.42,6500); z/=np.sqrt(np.mean(z**2))
zapis(nm,x*pad*.55+z*pf,-27)
