# Начинка купе: щель решётки, радиатор, двойные линзы фар, круглые фонари, трубы, высокое антикрыло, диски, салон.
from lib import *
import body
from body import B,low3,FC,RC,RIM,n,r,s
at=lambda o,d:B.hit(np.array([o],float),np.array([d],float))[0]
fy=lambda x,z:float(at((x,-1.35,z),(0,-1,0))[1]); ry=lambda x,z:float(at((x,1.35,z),(0,1,0))[1]); sx=lambda y,z:float(at((.3,y,z),(1,0,0))[0])
def slats(rim,xs,off,dep=.010,w=.0045,m='Black'):          # вертикальные планки ноздрей
    P=rim[0]; on=onrim(P)
    for x in xs:
        q=P[abs(P[:,0]-x)<.03]; a,b=q[:,2].min()+.004,q[:,2].max()-.004; zz=np.linspace(a,b,5); add('Body',m,*outward(*grid([[(x+dx,on(x,z)+off+o,z) for z in zz] for dx,o in((-w,.030),(-w,.004),(0,-dep*.4),(w,.004),(w,.030))]),(x,on(x,(a+b)/2)+.05,(a+b)/2)),40)
def mesh(rim,zs,xs,off,x1,sg=-1,m='Black',m2='RimDark',x0=0,mir=True):
    P=rim[0]; on=onrim(P)
    for z in zs:
        q=P[abs(P[:,2]-z)<.03]; a=max(x0,q[:,0].min()+.004) if x0 else 0; w=min(x1,q[:,0].max()-.004); X=np.linspace(a,w,8)
        add('Body',m,*outward(*grid([[(x,on(x,z)-sg*(off+o),z+dz) for x in X] for o,dz in((.030,.003),(.004,.0025),(.002,0),(.004,-.0025),(.030,-.003))]),((a+w)/2,0,z)),40)
    for x in xs:
        q=P[abs(P[:,0]-x)<.05]; a,b=q[:,2].min()+.004,q[:,2].max()-.004; add('Body',m2,*box((x,on(x,(a+b)/2)-sg*(off+.012),(a+b)/2),(.0022,.006,(b-a)/2),.0006),20)
# ---- щель решётки, радиатор, губа ----
rim=RIM['slot']; bowl(rim,(0,-1,0),.05,'Black',shrink=1.,mirror=False); mesh(rim,(.582,.606,.630),(),.014,.34)
rim=RIM['gril']; bowl(rim,(0,-1,0),.08,'Black',shrink=1.,mirror=False); mesh(rim,np.linspace(.268,.420,9),(.12,.24),.040,.36); mesh(rim,(.300,.385),(.33,),.022,.35)
L_=[]
for x in np.linspace(0,.80,14):
    y=fy(min(x,.80),.200) if x<.82 else fy(.80,.2)+.09*(x-.80)/.06; L_.append([(x,y+.05,.196),(x,y-.020,.186),(x,y-.026,.178),(x,y-.018,.170),(x,y+.05,.166)])
add('Body','Black',*outward(*grid(L_),(.4,-1.9,.18)),40)
add('Body','Plate',*box((0,fy(0,.47)-.006,.468),(.26,.004,.050),.002),20,mirror=False)
# ---- фары: две линзы и поворотник в углу под общим стеклом ----
rim=RIM['bump'][1]; bowl(rim,(.45,-.89,.08),.060,'Black',shrink=.95)
for x,z,R in((.492,.643,.048),(.612,.645,.048)):
    y=fy(x,z)+.030; drum((x,y,z),(.10,-1,.03),R,.06,28); lathe((x,y+.004,z),(.10,-1,.03),[(-.02,R*1.12),(.010,R*1.14),(.012,R*1.02),(-.02,R)],28,mat='Chrome')
cover(rim,(.45,-.89,.08),'GlassLight',bulge=.004,off=.001)
rim=RIM['bump'][3]; bowl(rim,(.3,-.95,0),.012,'Black',shrink=.97); cover(rim,(.3,-.95,0),'GlassOrange',bulge=.004,off=-.001)
rim=RIM['bump'][2]; bowl(rim,(.4,-.91,0),.08,'Black',shrink=.97); mesh(rim,(.335,.370),(.52,.60,.68),.03,.72) if 0 else None
# ---- корма: круглые фонари ----
for k,(c,R) in enumerate(((body.C1,.086),(body.C2,.066))):
    x,z,_=c; p=at((x,1.35,z),(0,1,0)); d=B.normal(np.array([p]))[0]; d=d/np.linalg.norm(d); m=p-d*.004
    bowl(RIM['tail'][1+k],tuple(d),.05,'Black',shrink=1.); lathe(tuple(m),tuple(d),[(-.05,R*.98),(-.002,R),(.004,R*.98),(.002,R*.94)],30,mat='Chrome')
    lathe(tuple(m),tuple(d),[(.002,R*.94),(.008,R*.80),(.009,R*.56)],30,mat='Taillight',ang=60); lathe(tuple(m),tuple(d),[(.009,R*.56),(.003,R*.52),(.002,R*.50)],30,mat='Chrome'); lathe(tuple(m),tuple(d),[(.002,R*.50),(.006,R*.3),(.007,.0005)],30,mat='Light' if k else 'GlassRed',ang=60)
rim=RIM['plate']; bowl(rim,(0,1,0),.020,'Black',shrink=1.,mirror=False); y=float(rim[0][:,1].min()); add('Body','Plate',*box((0,y-.008,.508),(.26,.004,.055),.002),20,mirror=False)
strip(ry,1,.215,.345,.488,.532,'GlassRed',-.004,nx=5)
x,z,R=body.X1; y=ry(x,z); lathe((x,y,z),(.03,1,0),[(-.30,R*.82),(.050,R*.94),(.058,R*.91),(.054,R*.82),(-.12,R*.80)],28,mat='Pipe'); lathe((x,y,z),(.03,1,0),[(-.12,R*.80),(-.12,.0005)],28,mat='Black')
for x in(.10,.24): add('Body','Black',*box((x,ry(x,.27)-.040,.262),(.005,.060,.070),.002),20)
# ---- высокое антикрыло на двух стойках ----
CH=[(0,0),(.012,.010),(.06,.018),(.13,.018),(.19,.024),(.232,.038),(.238,.034),(.222,.018),(.16,.000),(.09,-.007),(.04,-.008),(.012,-.006)]
def rib(x): return [(x,2.045+c,1.236+h+.010*(x/.85)**2) for c,h in CH]
R=[rib(x) for x in np.linspace(0,.852,7)]; V,F=grid(R,True); add('Wing','Paint',*outward(V,F,(.42,2.15,1.24)),45)
add('Wing','Black',*box((.857,2.162,1.222),(.004,.140,.060),.002),30)
zt=lambda x,y:float(at((x,y,.5),(0,0,1))[2])
for x in(.215,): add('Wing','Black',*outward(*grid([[(x+.011*k,1.830,zt(x,1.83)-.004),(x+.016*k,1.93,zt(x,1.93)-.006),(x+.016*k,1.985,zt(x,1.985)-.006),(x+.011*k,2.205,1.236),(x+.011*k,2.085,1.236)] for k in(-1,1)],True),(x,2.02,1.12)),30); add('Wing','Black',*box((x,1.910,zt(x,1.91)+.002),(.030,.100,.006),.003),30)
# ---- ручки, зеркала, дворники ----
rim=RIM['door'][1]; bowl(rim,(1,0,0),.018,'Black',shrink=.95); c=rim[0].mean(0); add('Body','Paint',*box((c[0]-.001,c[1],c[2]+.005),(.008,.074,.010),.005),35)
mirror((.868,-.440,1.010),.092,.060,(.735,-.500,.950))
for a,b in(((.08,-.905,.948),(-.54,-.815,.975)),((.57,-.830,.938),(.02,-.855,.985))): add('Body','Black',*tube([a,(a[0]*.6+b[0]*.4,a[1]+.016,a[2]+.018),b],.0055,6),60,mirror=False)
# ---- колёса, ниши, днище ----
wheel('F',(0,*FC),.325,.612,.872,.812,.242,.861,math.radians(90),spokes=6,hw=.34,ri=.085,hub=.046,mat='Rim',bolts=0); wheel('R',(0,*RC),.325,.612,.884,.822,.242,.872,math.radians(90),spokes=6,hw=.34,ri=.085,hub=.046,mat='Rim',bolts=0)
for c,rad in((FC,body.RF_+.005),(RC,body.RR_+.005)): arch((0,*c),rad,.50,.855,(-.10,math.pi+.10))
for P in([(0,-2.20,.182),(.50,-2.12,.182),(.50,1.80,.182),(0,1.80,.182)],[(.50,-.99,.182),(.840,-.99,.182),(.840,.96,.182),(.50,.96,.182)],[(.50,-2.12,.182),(.70,-1.98,.184),(.82,-1.74,.188),(.50,-1.74,.182)],[(0,1.80,.182),(.50,1.80,.182),(.50,2.08,.212),(0,2.12,.212)],[(.50,1.66,.226),(.82,1.66,.226),(.74,1.98,.222),(.50,2.08,.212)]): plate('Body','Black',P,up=(0,0,-1))
# ---- салон ----
ST=cabin(at,dy=-.110,dz=.045,w=.690,front=-.88,back=.50,shelf=(1.00,1.44),belt=.930,wall=(None,1.00),roof=1.222,mir=-.215,floor=.215,inset=.034)
ORG={'Wheel_F':(0,*FC),'Wheel_R':(0,*RC),'SteeringWheel':ST}
