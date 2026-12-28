# The theme of the Ride (Wagner, 1856, public domain) played by a small synthesizer: the song used when the recording is missing.
# Writes songs/ride_of_the_valkyries_motif.ogg. Needs numpy and ffmpeg.
import numpy as np, subprocess, os; os.makedirs('songs',exist_ok=True)
SR=44100; E8=.232; BAR=9*E8
N={'C':0,'C#':1,'D':2,'D#':3,'E':4,'F':5,'F#':6,'G':7,'G#':8,'A':9,'A#':10,'B':11}
def f(n): k=n[:-1]; return 440*2**((N[k]+12*(int(n[-1])+1)-69)/12)
A=[('F#3',['B3','F#3','B3','D4','B3']),(None,['D4','B3','D4','F#4','D4']),(None,['F#4','D4','F#4','A4','A3']),(None,['D4','A3','D4','F#4',None]),
   ('A3',['D4','A3','D4','F#4','D4']),(None,['F#4','D4','F#4','A4','F#4']),(None,['A4','F#4','A4','C#5','C#4']),(None,['F#4','C#4','F#4','A#4',None])]
CH=[('B1',['B','D','F#']),('B1',['B','D','F#']),('D2',['D','F#','A']),('D2',['D','F#','A']),('D2',['D','F#','A']),('D2',['D','F#','A']),('F#1',['F#','A','C#']),('F#1',['F#','A#','C#'])]
REP=2; T=BAR*8*REP; L=int(T*SR); mix=np.zeros((L,2)); rg=np.random.default_rng(3)
def add(x,t,p=0,g=1):
    i=int(t*SR); idx=(i+np.arange(len(x)))%L; mix[idx,0]+=x*g*np.sqrt((1-p)/2); mix[idx,1]+=x*g*np.sqrt((1+p)/2)      # wraps round: the end runs into the start
def brass(fr,d,br=1.0,acc=1.0):
    n=int((d+.12)*SR); t=np.arange(n)/SR; env=np.minimum(1,t/.028)*(.72+.28*np.exp(-t*7))*np.where(t<d*.93,1,np.exp(-(t-d*.93)*32)); y=np.zeros(n)
    vib=1+.0035*np.sin(2*np.pi*5.3*t)*np.clip((t-.25)*3,0,1); ph=2*np.pi*np.cumsum(fr*vib*(1-.012*np.exp(-t*45)))/SR
    for h in range(1,26):
        if fr*h>13000: break
        form=1/(1+((fr*h-900)/1500)**2)+.25; a=h**-.75*form*np.exp(-h/(4+13*br*np.minimum(1,env**1.5))); y+=a*np.sin(h*ph+rg.uniform(0,6.28))
    return y*env*acc*.22
def strings(fr,d):
    n=int((d+.05)*SR); t=np.arange(n)/SR; y=np.zeros(n)
    for dt in (-.004,.0025,.005):
        ph=2*np.pi*fr*(1+dt)*t+rg.uniform(0,6)
        for h in range(1,12):
            if fr*h<14000: y+=np.sin(h*ph)/h
    return y*np.minimum(1,t/.012)*np.where(t<d,1,np.exp(-(t-d)*70))*.05
def timp(fr,g=1):
    t=np.arange(int(1.1*SR))/SR; return g*.5*(np.sin(2*np.pi*(fr*t+1.2*np.exp(-t*18)))*np.exp(-t*4.2)+.3*np.sin(2*np.pi*fr*1.5*t)*np.exp(-t*7)+.1*rg.normal(size=len(t))*np.exp(-t*60))
def cym(d,g):
    t=np.arange(int(d*SR))/SR; x=rg.normal(size=len(t)); x=np.diff(x,prepend=0); return g*x*np.exp(-t*2.6)*.25
for r in range(REP):
    for b,(up,m) in enumerate(A):
        t0=(r*8+b)*BAR; du=[1.5*E8,.5*E8,E8,3*E8,3*E8]; t=t0; nxt=[(m[i],t0+sum(du[:i]),du[i]) for i in range(5) if m[i]]
        if m[4] is None: nxt[-1]=(nxt[-1][0],nxt[-1][1],5*E8)
        if up: nxt.append((up,t0-E8,E8*.9))
        for n,tt,d in nxt:
            ac=1.15 if d>2*E8 else .95
            for dt,p in ((-.002,-.35),(.0015,.1),(.003,.4)): add(brass(f(n)*(1+dt),d,1.0,ac*.62),tt+rg.uniform(0,.008),p)
            if r==1: add(brass(f(n)*2,d,.8,ac*.45),tt,.25); add(brass(f(n)/2,d,1.0,ac*.7),tt,-.2)
        root,ch=CH[b]
        # strings in semiquavers, woodwind trills
        up_=[c+str(o) for o in (4,5,6) for c in ch]; fr=sorted(f(x) for x in up_)
        for k in range(18):
            i=[0,1,2,3,4,5,6,5,4,3,2,1,2,3,4,5,6,7][k]; add(strings(fr[i%len(fr)],E8*.5),t0+k*E8/2,-.55+.03*k,.9)
        tr=fr[-2 if b%2 else -3]
        for k in range(36): add(strings(tr*(1 if k%2 else 2**(1/12 if ch[2]=='F#' and b<2 else 1/6)),E8*.25),t0+k*E8/4,.55,.42)
        for q in range(3):
            add(brass(f(root),2.6*E8,.5,.75),t0+q*3*E8,0); add(brass(f(root)*2,E8*.8,.5,.5),t0+(q*3+2)*E8,-.1)
            add(timp(f(root) if f(root)>50 else f(root)*2,1 if q==0 else .6),t0+q*3*E8,.05)
        if b in (0,4): add(cym(2.6,1.0 if r else .7),t0,.2)
        if b in (3,7): 
            for k in range(12): add(timp(f(root)*2 if f(root)<50 else f(root),.12+.05*k),t0+(5+k/3)*E8,0)
# hall: impulse response, wrapped round
n=int(2.0*SR); t=np.arange(n)/SR; out=np.zeros_like(mix)
for c in (0,1):
    ir=rg.normal(size=n)*np.exp(-t*3.6)*np.minimum(1,t/.015); s=np.fft.rfft(ir,L); fq=np.fft.rfftfreq(L,1/SR); s*=1/(1+(fq/3800)**2)*(fq/(fq+120)); s/=np.sqrt((np.abs(s)**2).mean()); out[:,c]=np.fft.irfft(np.fft.rfft(mix[:,c])*(1+.28*s),L)
out=np.tanh(out/np.percentile(np.abs(out),99.5)*1.15)*.89
(out*32767).astype('<i2').tofile('m.raw'); print('seconds',T)
subprocess.run('ffmpeg -y -loglevel error -f s16le -ar 44100 -ac 2 -i m.raw -c:a libvorbis -q:a 5 songs/ride_of_the_valkyries_motif.ogg && ffprobe -v error -show_entries format=duration,size -of csv=p=0 songs/ride_of_the_valkyries_motif.ogg',shell=True)
