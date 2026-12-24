# przestrojenie dźwięków kręgów (velivo-orbit/dzwieki/*.wav, 44,1 kHz stereo) z A = 440 na A = 432 Hz. Uruchomione raz, 2026-12-24; drugi raz obniżyłoby je jeszcze bardziej. Argumenty: folder z oryginałami, folder wyniku
import numpy as np,wave,glob,os,sys
for p in sorted(glob.glob(sys.argv[1]+'/*.wav')):
    w=wave.open(p);h=w.getframerate();x=np.frombuffer(w.readframes(w.getnframes()),'<i2').reshape(-1,2).astype(float);n=len(x);z=54*200;L=(n+z+53)//54*54;y=np.zeros((L,2));y[:n]=x;M=L*55//54;m=n*55//54;o=np.zeros((m,2))
    for c in range(2): o[:,c]=np.fft.irfft(np.fft.rfft(y[:,c]),M)[:m]*M/L
    v=wave.open(os.path.join(sys.argv[2],os.path.basename(p)),'wb');v.setnchannels(2);v.setsampwidth(2);v.setframerate(h);v.writeframes(np.clip(np.round(o),-32768,32767).astype('<i2').tobytes());v.close()
