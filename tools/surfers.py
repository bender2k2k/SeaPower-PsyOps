# Figures and boards of the two surfers: writes people/surfers.mesh and people/surfers.png. Needs numpy and Pillow.
import numpy as np, struct, math
from PIL import Image
# colours: columns of the palette; lower row = man 0, upper = man 1
COL=['skin','skin2','hair','shorts','shirt','board','stripe','foam']
R0=dict(skin=(196,140,104),skin2=(170,112,82),hair=(58,40,26),shorts=(164,44,36),shirt=(196,140,104),board=(232,222,196),stripe=(190,46,38),foam=(236,242,244))
R1=dict(skin=(150,100,70),skin2=(126,80,56),hair=(26,20,16),shorts=(92,96,62),shirt=(222,220,210),board=(226,196,92),stripe=(34,74,120),foam=(236,242,244))
im=np.zeros((64,128,4),np.uint8); im[...,3]=255
for i,c in enumerate(COL):
    im[32:,i*16:i*16+16,:3]=R0[c]; im[:32,i*16:i*16+16,:3]=R1[c]
class M:
    def __init__(s): s.v=[];s.n=[];s.u=[];s.t=[]
    def grid(s,P,N,c,closed=True):
        # P: rings x sides; N normals
        b=len(s.v); a,k=P.shape[:2]; u=((COL.index(c)+.5)/8,.25)
        for i in range(a):
            for j in range(k): s.v.append(P[i,j]); s.n.append(N[i,j]/max(1e-9,np.linalg.norm(N[i,j]))); s.u.append(u)
        for i in range(a-1):
            for j in range(k):
                q=(j+1)%k; A,B,C,D=b+i*k+j,b+i*k+q,b+(i+1)*k+q,b+(i+1)*k+j
                for t in ((A,B,C),(A,C,D)):
                    p=[np.array(s.v[x]) for x in t]; cr=np.cross(p[1]-p[0],p[2]-p[0])
                    if np.linalg.norm(cr)<1e-9: continue
                    m=sum(np.array(s.n[x]) for x in t); s.t.append(t if cr@m>0 else (t[0],t[2],t[1]))
    def limb(s,a,b,r0,r1,c,k=6,flat=1.0,up=None):
        a,b=np.array(a,float),np.array(b,float); d=b-a; L=np.linalg.norm(d); d/=L
        x=np.cross(d,up if up is not None else ([0,1,0] if abs(d[1])<.9 else [0,0,1])); x/=np.linalg.norm(x); y=np.cross(x,d)
        prof=[(-r0*.8,.02,-1),(-r0*.45,r0*.8,-.6),(L*.3,r0*1.02,0),(L*.75,(r0+r1)/2,0),(L+r1*.45,r1*.8,.6),(L+r1*.8,.02,1)]
        P=np.zeros((len(prof),k,3));N=P.copy()
        for i,(h,r,z) in enumerate(prof):
            for j in range(k):
                q=2*math.pi*j/k; o=x*math.cos(q)+y*math.sin(q)*flat; P[i,j]=a+d*h+o*r; N[i,j]=x*math.cos(q)+y*math.sin(q)/flat+d*z*1.6
        s.grid(P,N,c)
    def ball(s,c,r,col,sc=(1,1,1),k=8,m=5):
        P=np.zeros((m+1,k,3));N=P.copy()
        for i in range(m+1):
            t=math.pi*i/m
            for j in range(k):
                q=2*math.pi*j/k; n=np.array([math.sin(t)*math.cos(q),math.cos(t),math.sin(t)*math.sin(q)]); P[i,j]=np.array(c)+n*r*np.array(sc); N[i,j]=n/np.array(sc)
        s.grid(P,N,col)
    def board(s,F):
        # board 2.75 m long along z, nose up; F: local point -> world
        st=[(-1.36,.05,.10),(-1.28,.16,.05),(-.8,.255,.01),(0,.285,0),(.7,.255,.02),(1.15,.15,.09),(1.38,.02,.17)]
        for c,w0,w1,h in (('board',1,1,.035),('stripe',.13,.13,.041)):
            P=np.zeros((len(st),6,3));N=P.copy()
            for i,(z,w,y) in enumerate(st):
                for j,(a,b) in enumerate(((1,0),(.72,1),(-.72,1),(-1,0),(-.72,-1),(.72,-1))):
                    p=np.array([a*w*w0,y+b*h*min(1,w*5),z]); P[i,j]=F(p); N[i,j]=F(p+np.array([a*.4,b,0]))-F(p)
            s.grid(P,N,c)
def head(m,c,fwd):
    c=np.array(c,float); f=np.array(fwd,float); m.ball(c,.115,'skin',(.85,1.08,.95)); m.ball(c-f*.022+np.array([0,.035,0]),.122,'hair',(.9,.95,.98))
def body(m,hip,chest,neckup,leg,arm,hd,fwd,shirt=True):
    hip,chest=np.array(hip,float),np.array(chest,float)
    side=np.array(neckup,float)          # line of the shoulders
    d=(chest-hip)/np.linalg.norm(chest-hip); fr=np.cross(side,d)
    m.limb(hip+d*.02,chest,.145,.175,'shirt',8,.62,up=fr)
    m.limb(hip-d*.06,hip+d*.07,.15,.15,'shorts',8,.68,up=fr)
    m.limb(chest+d*.13,np.array(hd)-d*.05,.055,.05,'skin2',6); head(m,hd,fwd)
    for sgn,(k,a) in zip((1,-1),leg):
        h=hip+side*sgn*.09-d*.05; k,a=np.array(k,float),np.array(a,float); m.limb(h,h+(k-h)*.62,.088,.08,'shorts'); m.limb(h+(k-h)*.55,k,.068,.055,'skin'); m.limb(k,a,.055,.036,'skin2')
    for sgn,(e,w) in zip((1,-1),arm):
        s=chest+side*sgn*.19+d*.06; e,w=np.array(e,float),np.array(w,float); m.limb(s,e,.05,.04,'skin'); m.limb(e,w,.038,.028,'skin2'); m.ball(w+(w-e)/np.linalg.norm(w-e)*.06,.045,'skin2',k=6,m=4)
        # enough for hands and feet
def feet(m,l):
    for a,d in l: a=np.array(a,float); d=np.array(d,float); m.limb(a,a+d*.17,.042,.035,'skin2')
O={}
I=lambda p:np.array(p,float)
def lift(h): return lambda p:np.array([p[0],p[1]+h,p[2]])
# in the air, board under the right arm
m=M(); m.board(lambda p:np.array([.36+p[1],.95+p[0],p[2]+.05]))
body(m,(0,.95,0),(0,1.42,.05),(1,0,0),[((.12,.62,.22),(.13,.22,.02)),((-.12,.66,.26),(-.14,.28,.05))],[((.33,1.2,-.02),(.45,1.0,.18)),((-.48,1.62,.05),(-.66,1.86,.12))],(0,1.74,.09),(0,0,1)); feet(m,[((.13,.2,.02),(0,-.5,.86)),((-.14,.26,.05),(0,-.5,.86))]); O['jump']=m
# prone, chest up, one arm at a time
for n,s in (('paddle1',1),('paddle2',-1)):
    m=M(); m.board(lift(.03))
    A={1:((.42,.16,.50),(.48,.02,.78)),-1:((-.43,.12,.02),(-.44,-.05,-.22))}
    arm=[A[1],A[-1]] if s>0 else [((.43,.12,.02),(.44,-.05,-.22)),((-.42,.16,.50),(-.48,.02,.78))]
    body(m,(0,.17,-.20),(0,.27,.24),(1,0,0),[((.10,.13,-.66),(.09,.14,-1.06)),((-.10,.13,-.66),(-.10,.20,-1.05))],arm,(0,.46,.52),(0,0,1)); feet(m,[((.09,.13,-1.08),(0,.2,-.98)),((-.10,.2,-1.07),(0,.35,-.93))]); O[n]=m
# standing across, knees bent, wake
m=M(); m.board(lift(.05))
body(m,(-.04,.66,-.10),(.07,1.08,.04),(0,0,1),[((.16,.50,.34),(.0,.16,.42)),((.17,.46,-.42),(.02,.16,-.52))],[((.10,1.16,.52),(.16,1.22,.80)),((.02,1.22,-.42),(.0,1.40,-.68))],(.13,1.40,.13),(.35,0,.94)); feet(m,[((.0,.13,.42),(.95,-.05,.3)),((.02,.13,-.52),(1,-.05,.1))])
rr=np.random.default_rng(7)
for sg in (1,-1):       # two lines of foam that die out astern
    n=9; P=np.zeros((n,3,3)); N=np.zeros((n,3,3))
    for i in range(n):
        u=i/(n-1); z=.45-2.3*u; x=.24+.52*u; h=(.20*math.sin(math.pi*min(1,u*1.25+.08))+.02)*(1.35 if i%2 else .7)*(1-.5*u); w=.05+.12*u*(1.2 if i%2 else .8)
        P[i]=[[sg*(x-w),-.04,z],[sg*(x+.03),h if 0<i<n-1 else 0,z-.06],[sg*(x+w),-.04,z]]; N[i]=[[-sg*.7,.8,.1],[0,1,.1],[sg*.7,.8,.1]]
    b0=len(m.v)
    for i in range(n):
        for j in range(3): m.v.append(P[i,j]); m.n.append(N[i,j]/np.linalg.norm(N[i,j])); m.u.append(((7+.5)/8,.25))
    for i in range(n-1):
        for j in range(2):
            q=b0+i*3+j
            for t in ((q,q+1,q+4),(q,q+4,q+3)):
                p=[np.array(m.v[x]) for x in t]; cr=np.cross(p[1]-p[0],p[2]-p[0]); m.t.append(t if cr@sum(np.array(m.n[x]) for x in t)>0 else (t[0],t[2],t[1]))
O['ride']=m
# ashore, board upright
m=M(); m.board(lambda p:np.array([.47+p[0]*.94+p[2]*.03,1.36+p[2],.02-p[1]]))
body(m,(0,.96,0),(0,1.42,.01),(1,0,0),[((.12,.52,.05),(.15,.10,.0)),((-.13,.52,.03),(-.17,.10,-.02))],[((.35,1.28,.08),(.40,1.5,.13)),((-.33,1.22,-.04),(-.20,1.0,.12))],(0,1.75,.04),(0,0,1)); feet(m,[((.15,.06,.0),(.15,-.1,.98)),((-.17,.06,-.02),(-.2,-.1,.97))]); O['beach']=m
# splash: a crown, scaled by the plugin
m=M(); k=14; r=np.random.default_rng(4); P=np.zeros((3,k,3));N=P.copy()
for j in range(k):
    q=2*math.pi*j/k; c,s=math.cos(q),math.sin(q); h=r.uniform(.8,2.0) if j%2 else .5; P[0,j]=(c*.55,-.05,s*.55);P[1,j]=(c*.75,h*.6,s*.75);P[2,j]=(c*1.05,h,s*1.05);N[:,j]=(c,.7,s)
m.grid(P,N,'foam'); 
P2=P*np.array([.97,1,.97]); m.grid(P2,-N*np.array([1,-1,1]),'foam'); O['splash']=m
import os; os.makedirs('people',exist_ok=True)
with open('people/surfers.mesh','wb') as f:
    f.write(b'BPM1'+struct.pack('<i',len(O)))
    for n,m in O.items():
        f.write(struct.pack('<i',len(n))+n.encode()+struct.pack('<ii',len(m.v),len(m.t)*3))
        for v,no,u in zip(m.v,m.n,m.u): f.write(struct.pack('<8f',*v,*no,*u))
        f.write(np.array(m.t,'<u2').tobytes()); print(n,len(m.t),'triangles')
Image.fromarray(im).save('people/surfers.png')
