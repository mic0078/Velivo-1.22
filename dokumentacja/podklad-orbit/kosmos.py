# trzy utwory z 2026-12-24 w rodzinie „Płynącego synthu”: 7 Nieważkość, 8 Daleki chór, 9 Światło gwiazd, 10 Zaćmienie słońca, 11 Lot komety, 12 Wschód planety. Tonacje: zgodnosc.py. Potem: python pakuj-adp.py <nazwa> 24000
exec(open('baza.py').read().replace('SR=44100','SR=24000'))
import sys
ktore=sys.argv[1:] or ['7','8','9','10','11','12']
def pila(f,am,cut,det=.055,n=9):
    o=np.zeros((2,N))
    for c in range(2):
        for d in(-1.0,-.35,.4,1.0):
            for k in range(1,n):
                ff=q(f*k*2**(d*(det+.012*c)/12))
                if ff>4200: break
                o[c]+=k**-1.0*np.exp(-(ff/(cut if c==0 else np.roll(cut,int(1.3*SR))))**2)*np.sin(2*np.pi*ff*t+rg.random()*6.28)
    return o*am/4
def norm(x,r): return x/np.sqrt(np.mean(x**2))*r
def nuta(z,cz,m,g,p,zanik,atak=.012,alik=((2.0,.3,.55),(3.01,.08,.3))):   # miękki dźwięk z wybrzmieniem przechodzącym przez koniec pętli
    d=(t-cz)%L;f=midi(m);s=np.exp(-d/zanik)*np.sin(2*np.pi*f*d)
    for r,a,w in alik: s+=a*np.exp(-d/(zanik*w))*np.sin(2*np.pi*f*r*d)
    s*=np.where(d<atak,.5-.5*np.cos(np.pi*d/atak),1)*np.where(d>L-4,np.clip((L-d)/4,0,1),1)*g; z[0]+=s*np.sqrt(1-p); z[1]+=s*np.sqrt(p)
if '7' in ktore:   # Nieważkość: szerokie akordy bez pośpiechu, bas kołysze się jak oddech, wysoko szklany połysk
    rg=np.random.default_rng(71); cut=480+980*(.6*lfo(2,-.6)+.25*lfo(3,1.9)+.15*lfo(7,.4))**1.4; x=np.zeros((2,N))
    for i,a in enumerate([(43,55,62,66,69,74),(40,55,59,64,66,71),(36,55,60,64,67,74),(38,57,62,66,69,73)]):
        for j,m in enumerate(a): x+=pila(midi(m),okno(i*16+8+(j-2.5)*.8,15.6,.9)*(.8*(.7+.3*lfo(16,.5)) if j==0 else .38),cut)
    z=np.zeros((2,N))
    for k,m in enumerate((78,81,83,86,90)): z+=glos(midi(m),2,2.4,lfo(2+k%3,k*1.7)**4,.5)
    x=norm(x,.3)+norm(z,.026)+np.array([szum(400,1800)*.007*(.3+.7*lfo(2)),szum(400,1800)*.007*(.3+.7*lfo(2,1.6))]); zapis('7-niewazkosc',pogl(x,7.5,.6,5000),-24.5)
if '8' in ktore:   # Daleki chór: głosy śpiewające „aa” i „oo”, które wolno w siebie przechodzą
    rg=np.random.default_rng(81); x=np.zeros((2,N)); mor=lfo(3,-1.0)
    def form(f):
        def p(*w): return sum(g*np.exp(-.5*((f-c)/b)**2) for c,b,g in w)
        return p((720,110,1),(1150,150,.5),(2700,260,.16))*mor+p((360,80,1),(760,110,.42),(2500,260,.07))*(1-mor)+.1/(1+f/300)
    def spiew(f,am,ile=4):
        for c in range(2):
            for v in range(ile):
                det=2**(rg.normal()*.075/12); ph=rg.random()*6.28; wib=.0032*np.sin(2*np.pi*q(4.4+rg.random()*1.1)*t+rg.random()*6.28)*(.5+.5*lfo(3+v,v)); f0=q(f*det); fz=2*np.pi*f0*t+f0*wib/4.8*2*np.pi
                for k in range(1,18):
                    if f0*k>3600: break
                    x[c]+=np.sin(k*fz+ph*k)*form(f0*k)*k**-.35*am/ile
    for i,a in enumerate([(45,57,60,64,69),(41,57,60,65,69),(48,55,60,64,67),(43,55,59,62,67)]):
        for j,m in enumerate(a): spiew(midi(m),okno(i*16+8+(j-2)*1.0,15.4,.9)*(.6 if j==0 else .42))
    cut=np.full(N,520.); b=np.zeros((2,N))
    for i,m in enumerate((33,41,36,43)): b+=pila(midi(m),okno(i*16+8,15.4,.9),cut,.03,6)
    zapis('8-daleki-chor',pogl(norm(x,.28)+norm(b,.13),8,.66,4600),-24.5)
if '9' in ktore:   # Światło gwiazd: ciepłe tło i powolna, miękka fala pojedynczych dźwięków z echem
    rg=np.random.default_rng(91); cut=430+620*(.6*lfo(2,.3)+.4*lfo(3,2.2))**1.3; x=np.zeros((2,N)); z=np.zeros((2,N)); ak=[(38,57,61,64,66),(35,57,59,62,66),(43,55,59,62,69),(45,57,59,64,69)]
    fala=[(0,2,4,3),(1,3,4,2),(0,3,2,4),(1,2,4,3)]
    for i,a in enumerate(ak):
        for j,m in enumerate(a): x+=pila(midi(m),okno(i*16+8+(j-2)*.8,15.2,.9)*(.78 if j==0 else .36),cut)
        for r in range(4):
            for s,g0 in enumerate(fala[(i+r)%4]):
                cz=i*16+2+r*4+s*1.0+rg.normal()*.012; m=a[max(1,g0)]+12+(12 if (r+s)%5==4 else 0); g=(.55+.3*np.sin(np.pi*(r*4+s+.5)/16))*(.85+.3*rg.random()); p=.5+.32*np.sin(2*np.pi*(r*4+s)/7+i)
                nuta(z,cz,m,g,p,1.5,.03)
                for e in(1,2,3): nuta(z,cz+e*.75,m,g*.42**e,1-p if e%2 else p,1.2,.05,())
    zapis('9-swiatlo-gwiazd',pogl(norm(x,.27)+norm(z,.12),6.5,.5,5200),-24.5)
if '10' in ktore:   # Zaćmienie słońca: głęboki, ciemny ton i korona wysokich alikwotów, które zapalają się i gasną
    rg=np.random.default_rng(101); cut=300+520*(.6*lfo(1,-1.57)+.4*lfo(3,.6))**1.4; x=np.zeros((2,N)); z=np.zeros((2,N))
    for i,a in enumerate([(40,52,59,64,67,71),(36,55,60,64,67,71),(45,57,60,64,67,72),(47,54,59,62,66,71)]):
        for j,m in enumerate(a): x+=pila(midi(m),okno(i*16+8+(j-2.5)*.7,15.8,.9)*(.95 if j==0 else .36),cut)
        for j,m in enumerate(a[2:]): z+=glos(midi(m+12),3,1.9,okno(i*16+9+j*2.4,5.5,1.6)*(.7+.3*lfo(9+j,j)),.7)
    zapis('10-zacmienie-slonca',pogl(norm(x,.3)+norm(z,.045)+np.array([szum(150,600)*.012*lfo(2),szum(150,600)*.012*lfo(2,1.5)]),8,.62,4800),-24.5)
if '11' in ktore:   # Lot komety: łagodny puls akordów, nad nim powolna melodia z długim, świetlistym warkoczem
    rg=np.random.default_rng(111); cut=460+760*(.55*lfo(2,-.9)+.45*lfo(4,1.2))**1.3; x=np.zeros((2,N)); z=np.zeros((2,N)); puls=.72+.28*lfo(32,-1.57)**1.5
    for i,a in enumerate([(41,53,60,64,67),(36,55,60,62,67),(38,57,60,65,69),(34,58,62,65,69)]):
        for j,m in enumerate(a): x+=pila(midi(m),okno(i*16+8+(j-2)*.8,15.4,.9)*(.72 if j==0 else .4*puls),cut)
    for cz,m,g in ((1,76,.9),(4,79,.8),(7,84,.75),(12,81,.6),(17,79,.85),(20,76,.7),(23,74,.75),(28,72,.6),(33,77,.85),(36,81,.8),(39,84,.7),(44,79,.6),(49,77,.8),(52,74,.75),(55,81,.65),(60,79,.5)):
        p=.5+.3*np.sin(cz*.7); nuta(z,cz,m,g,p,2.6,.09,((2.0,.18,.6),))
        for e in range(1,6): nuta(z,cz+e*.5,m,g*.5*.66**e,.5+(.38 if e%2 else -.38),1.3,.06,())
    zapis('11-lot-komety',pogl(norm(x,.28)+norm(z,.115),7,.55,5000),-24.5)
if '12' in ktore:   # Wschód planety: smyczkowa plama, która jaśnieje przez całą pętlę i znów łagodnie przygasa, z szumem oceanu
    rg=np.random.default_rng(121); jas=lfo(1,-1.57); cut=420+1250*jas**1.6; x=np.zeros((2,N)); z=np.zeros((2,N))
    for i,a in enumerate([(38,57,62,66,69),(43,55,62,67,71),(45,57,64,69,73),(42,57,61,66,69)]):
        for j,m in enumerate(a):
            am=okno(i*16+8+(j-2)*.9,15.6,.9); x+=pila(midi(m),am*(.75 if j==0 else .4)*(1+.05*np.sin(2*np.pi*q(4.9+.2*j)*t+j)),cut,.075,10)
            if j>1: z+=glos(midi(m+12),4,1.8,am*(.15+.85*jas**2)*(.8+.2*lfo(5+j,j)),.6)
    fale=np.array([szum(250,1500)*(.15+.85*lfo(8,-1.2)**2.2),szum(250,1500)*(.15+.85*lfo(8,-.5)**2.2)])
    zapis('12-wschod-planety',pogl(norm(x,.28)+norm(z,.06)+fale*.022,7.5,.58,5200),-24.5)
