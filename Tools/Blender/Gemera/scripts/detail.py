# Начинка шведского четырёхместного: пасть, фары-щели, фонари, выхлопы под стеклом кормы, диски, салон на четверых.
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
        q=P[abs(P[:,0]-x)<.05]; a,b=q[:,2].min()+.004,q[:,2].max()-.004; add('Body',m2,*tube([(x,on(x,z)-sg*(off+.012),z) for z in np.linspace(a,b,5)],.0026,4),60)
zt=lambda x,y:float(at((x,y,.30 if y<-1.7 else .56),(0,0,1))[2])
# ---- пасть, фары-щели, губа ----
rim=RIM['bump'][1]; bowl(rim,(.05,-1,0),.10,'Black',shrink=.96); mesh(rim,np.linspace(.235,.375,7),np.linspace(.05,.76,19),.030,.80,x0=.012)
rim=RIM['bump'][2]; bowl(rim,(.05,-1,0),.06,'Black',shrink=.95)
rim=RIM['bump'][3]; dL=(.35,-.90,.25); bowl(rim,dL,.050,'Black',shrink=.92)
def led(P,off,w,m='Light'): add('Body',m,*tube([(x,fy(x,z)+off,z) for x,z in body.sm(P,5)],w,8),60)
led([(.565,.474),(.665,.474),(.785,.508),(.835,.534)],.012,.0055)
for x,z in((.660,.497),(.722,.515),(.780,.531)): c=(x,fy(x,z)+.022,z); lathe(c,(.25,-1,.10),[(-.02,.0165),(.006,.0165),(.010,.0140)],18,mat='Chrome'); lathe(c,(.25,-1,.10),[(.004,.0142),(.010,.008),(.011,.0005)],18,mat='Light')
cover(rim,dL,'GlassLight',bulge=.002,off=.001)
L_=[]
for x in np.linspace(0,.80,18):
    y=fy(x,.185); L_.append([(x,y+.05,.180),(x,y-.034,.170),(x,y-.046,.162),(x,y-.034,.152),(x,y+.05,.148)])
add('Body','Black',*outward(*grid(L_),(.4,-1.95,.164)),40)
for x in(.30,.42):
    y=-1.545+.40*x; add('Body','Black',*box((x,y,zt(x,y)+.001),(.045,.012,.004),.0015),20)
# ---- заборник в борту ----
rim=RIM['quarter'][1]; bowl(rim,(1,-.35,0),.080,'Black',shrink=.96)
# ---- корма ----
T=RIM['tail']
bowl(T[1],(0,1,0),.030,'Black',shrink=.97); led_=lambda P,off,w:add('Body','Taillight',*tube([(x,ry(x,z)+off,z) for x,z in body.sm(P,5)],w,8),60); led_([(.02,.700),(.24,.700),(.445,.702)],-.010,.0065)
bowl(T[2],(.35,1,0),.080,'Black',shrink=.96); mesh(T[2],np.linspace(.300,.490,7),np.linspace(.62,.81,6),.026,.83,sg=1,x0=.575)
bowl(T[3],(0,1,0),.035,'Black',shrink=.97); add('Body','Plate',*box((0,ry(.02,.478)-.018,.478),(.25,.004,.045),.002),20,mirror=False)
bowl(T[4],(.45,.85,.25),.045,'Black',shrink=.92); led_([(.590,.735),(.680,.728),(.815,.727)],-.012,.0085); led_([(.625,.748),(.740,.749),(.812,.742)],-.014,.0060); cover(T[4],(.45,.85,.25),'GlassRed',bulge=.002,off=.001)
for x in(.16,.32,.50): add('Body','Black',*box((x,ry(x,.21)+.000,.205),(.0045,.095,.055),.002),20)
R=[]
for x in np.linspace(0,.74,12): y=ry(min(x,.68),.19); R.append([(x,y-.05,.196),(x,y+.045,.192),(x,y+.058,.184),(x,y+.045,.176),(x,y-.05,.174)])
add('Body','Black',*outward(*grid(R),(.4,2.05,.185)),40)
# ---- задняя палуба: два титановых выхлопа под стеклом ----
rim=RIM['mid'][1]; bowl(rim,(0,0,1),.170,'Black',shrink=1.)
for y,x in((1.36,.250),): lathe((x,y,.880),(0,.45,.90),[(-.08,.060),(.050,.066),(.058,.062),(.050,.055),(-.05,.050)],26,mat='Pipe'); lathe((x,y,.880),(0,.45,.90),[(-.05,.050),(-.05,.0005)],22,mat='Black')
R=[[(x,y,zz+(y-1.3)*-.22) for y in(1.06,1.10,1.52,1.56)] for x,zz in((0,.900),(.070,.900),(.100,.880),(.105,.800))]; add('Body','Metal',*outward(*grid(R),(.03,1.3,.75)),40)
for y in np.linspace(1.12,1.50,6): add('Body','RimDark',*box((.0,y,.905+(y-1.3)*-.22),(.075,.012,.008),.002),20,mirror=False)
# ---- ручка, зеркала-камеры, дворник ----
rim=RIM['door'][1]; bowl(rim,(1,0,0),.018,'Black',shrink=.95)
mirror((.935,-.700,.900),.074,.038,(.782,-.760,zt(.782,-.760)-.004),mat='Paint')
for a,b in(((.04,-1.300,.775),(-.52,-1.075,.785)),): add('Body','Black',*tube([a,(a[0]*.6+b[0]*.4,a[1]+.040,a[2]+.028),b],.0055,6),60,mirror=False)
# ---- колёса, ниши, днище ----
wheel('F',(0,*FC),.320,.690,.944,.888,.258,.934,math.radians(90),spokes=11,hw=.50,ri=.075,hub=.043,mat='Rim',bolts=0); wheel('R',(0,*RC),.333,.690,.972,.912,.268,.961,math.radians(90),spokes=11,hw=.50,ri=.080,hub=.043,mat='Rim',bolts=0)
for c,rad,xo in((FC,body.RF_+.005,.865),(RC,body.RR_+.005,.890)): arch((0,*c),rad,.62,xo,(-.10,math.pi+.10))
for P in([(0,-2.06,.164),(.45,-1.94,.164),(.45,1.84,.164),(0,1.84,.164)],[(.45,-1.04,.164),(.905,-1.04,.164),(.905,1.10,.164),(.45,1.10,.164)],[(.45,-1.94,.164),(.68,-1.86,.166),(.82,-1.76,.170),(.45,-1.72,.164)],[(0,1.84,.164),(.45,1.84,.164),(.45,2.00,.180),(0,2.06,.180)],[(.45,1.80,.190),(.84,1.80,.192),(.74,1.90,.186),(.45,1.99,.180)]): plate('Body','Black',P,up=(0,0,-1))
# ---- салон ----
ST=cabin(at,dy=-.160,dz=-.080,w=.620,front=-.90,back=.42,shelf=(.96,1.02),belt=.800,bench=True,wall=(None,.94),roof=1.085,mir=-.420,cx=.35,floor=.190,inset=.050)
ORG={'Wheel_F':(0,*FC),'Wheel_R':(0,*RC),'SteeringWheel':ST}
