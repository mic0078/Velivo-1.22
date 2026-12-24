exec(open('baza.py').read().replace('SR=44100','SR=24000').replace(';L=64;',';L=8;'))
z=np.zeros((2,N)); rg=np.random.default_rng(4)
def dzw(cz,m,g,p):
    d=((t-cz)%L);f=midi(m);e=np.minimum(d/.008,1);s=e*(np.sin(2*np.pi*f*d)*np.exp(-d/1.1)+.45*np.sin(2*np.pi*f*2*d)*np.exp(-d/.55)+.16*np.sin(2*np.pi*f*3.01*d)*np.exp(-d/.25))*g;z[0]+=s*np.sqrt(1-p);z[1]+=s*np.sqrt(p)
for k,(a,b) in enumerate((((69,73,76,81),0),((71,74,78,83),4))):
    for r in(0,1.6):
        for i,m in enumerate(a): dzw(b+r+i*.2,m,.8 if r==0 else .6,.35+.1*i)
x=pogl(z,1.6,.3,8000); zapis('alarm',x,-17)
