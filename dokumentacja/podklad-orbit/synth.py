exec(open('baza.py').read().replace('SR=44100','SR=24000'))
rg=np.random.default_rng(33)
# delikatny synth: rozstrojone pily, filtr wolno sie otwiera i zamyka, akordy przelewaja sie jeden w drugi
cut=520+1150*(.55*lfo(2,-1.2)+.3*lfo(3,.7)+.15*lfo(5,2.1))**1.3; cut2=(cut*1.15)
def pila(f,am,sz=.5):
    o=np.zeros((2,N))
    for c in range(2):
        for d in(-1.0,-.35,.4,1.0):
            for k in range(1,9):
                ff=q(f*k*2**(d*(.055+.012*c)/12)); 
                if ff>4200: break
                o[c]+=(k**-1.0)*np.exp(-(ff/(cut if c==0 else np.roll(cut,int(1.3*SR))))**2)*np.sin(2*np.pi*ff*t+rg.random()*6.28)
    return o*am/4
ak=[(41,57,60,64,67),(45,55,60,64,71),(38,57,60,65,69),(43,55,59,62,69)]
x=np.zeros((2,N))
for i,a in enumerate(ak):
    for j,m in enumerate(a): x+=pila(midi(m),okno(i*16+8+(j-2)*.9,15.2,.9)*(.75 if j==0 else .42))
# jeden wysoki, ledwo slyszalny glos, plynnie zmienia wysokosc
nuty=[76,72,74,77,72,71,74,76];h=np.zeros(N)
for i,m in enumerate(nuty): h+=okno(i*8+4,8,1)*m
f=midi(h); f*=round(np.sum(f)/SR)/(np.sum(f)/SR); fz=2*np.pi*np.cumsum(f)/SR; g=.1*(.25+.75*lfo(4,.4)**2); wb=1+0*t
y=np.array([np.sin(fz+.12*np.sin(2*np.pi*q(4.3)*t))*g,np.sin(fz+.12*np.sin(2*np.pi*q(4.3)*t+1.4))*g]); x/=np.sqrt(np.mean(x**2)); x=x*.3+y
zapis('6-plynacy-synth',pogl(x,6.5,.55,5200),-24.5)
