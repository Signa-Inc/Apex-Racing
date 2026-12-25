# Начинка гибридного суперкара: пасть со стойкой, Г-образные фары, круглые фонари, трубы, мотор под стеклом, диски, салон.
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
zt=lambda x,y:float(at((x,y,.36),(0,0,1))[2]); xs=lambda y,z:float(at((.10,y,z),(1,0,0))[0])
# ---- пасть, губа, ноздри капота ----
rim=RIM['bump'][1]; bowl(rim,(.10,-1,0),.11,'Black',shrink=.96); mesh(rim,np.linspace(.250,.380,8),np.linspace(.06,.55,16),.034,.60,x0=.04)
L_=[]
for x in np.linspace(0,.80,15):
    y=fy(x,.200); L_.append([(x,y+.05,.196),(x,y-.026,.186),(x,y-.034,.178),(x,y-.024,.166),(x,y+.05,.162)])
add('Body','Black',*outward(*grid(L_),(.4,-1.9,.178)),40)
rim=RIM['hood'][1]; bowl(rim,(0,-.45,1),.055,'Black',shrink=.96)
# ---- фары ----
rim=RIM['fend'][1]; dL=(.25,-.55,.80); bowl(rim,dL,.050,'Black',shrink=.94)
c=(.612,-1.835,zt(.612,-1.835)-.022); drum(c,(.10,-.85,.52),.036,.05,22)
for (x0,y0),(x1,y1) in(((.690,-1.790),(.822,-1.500)),):
    P=[(x0+(x1-x0)*u,y0+(y1-y0)*u,zt(x0+(x1-x0)*u,y0+(y1-y0)*u)-.010) for u in np.linspace(0,1,9)]; add('Body','Light',*tube(P,.0065,8),60)
for u in np.linspace(.12,.88,6):
    x=.655+.130*u; y=-1.745+.235*u; add('Body','Chrome',*box((x,y,zt(x,y)-.018),(.016,.009,.004),.002),30)
cover(rim,dL,'GlassLight',bulge=.003,off=.001)
# ---- заборник в борту ----
rim=RIM['quarter'][1]; bowl(rim,(.88,-.45,.1),.09,'Black',shrink=.93)
# ---- корма: решётка, стойка, круглые фонари, трубы ----
rim=RIM['op']; bowl(rim,(0,1,0),.12,'Black',shrink=1.,mirror=False); mesh(rim,np.linspace(.500,.670,8),np.linspace(.08,.57,14),.050,.63,sg=1,x0=.05)
Z=np.linspace(.340,.720,12); R=[[(sx*w,ry(0.004,z)+q,z) for z in Z] for sx,w,q in((-1,.052,-.09),(-1,.046,-.012),(-1,.030,.0),(1,.030,.0),(1,.046,-.012),(1,.052,-.09))]; add('Body','Paint',*outward(*grid(R),(0,2.2,.53)),40,mirror=False)
rim=RIM['tail'][1]; q=rim[0].mean(0); y0=float(rim[0][:,1].max()); dT=(.30,.95,.05); bowl(rim,dT,.05,'Black',shrink=.92)
c=(q[0]-.003,q[1]-.010,q[2]); lathe(c,dT,[(-.05,.055),(.004,.055),(.012,.050),(.014,.043),(.008,.038)],28,mat='GlassRed'); lathe(c,dT,[(.008,.038),(.012,.036),(.012,.0005)],28,mat='Taillight')
lathe(c,dT,[(.012,.016),(.016,.014),(.016,.0005)],18,mat='Chrome')
for x,z in((.480,.420),(.580,.426)): y=ry(x,z); lathe((x,y,z),(0,1,0),[(-.20,.040),(.022,.045),(.028,.043),(.025,.037),(-.12,.036)],26,mat='Pipe'); lathe((x,y,z),(0,1,0),[(-.12,.036),(-.12,.0005)],26,mat='Black')
add('Body','Plate',*box((.250,ry(.250,.430)-.030,.430),(.13,.004,.045),.002),20,mirror=False)
for x in(.24,.38,.52): add('Body','Black',*box((x,ry(x,.25)-.055,.245),(.005,.085,.070),.002),20)
# ---- мотор под стеклом ----
ZD=lambda x,y:float(body.ROOF(np.array([y]))[0])-.14*x*x
rim=RIM['deck'][1]; bowl(rim,(0,0,1),.170,'Black',shrink=1.)
R=[[(x,y,zz+(y-1.2)*-.18) for y in(.84,.88,1.46,1.50)] for x,zz in((.050,.790),(.065,.880),(.125,.895),(.170,.870),(.180,.790))]; add('Body','Red',*outward(*grid(R),(.11,1.2,.80)),40)
for y in np.linspace(.92,1.42,6): add('Body','Metal',*tube([(.180,y,.835-(y-1.2)*.18),(.215,y,.845-(y-1.2)*.18),(.245,y,.790-(y-1.2)*.18)],.014,10),60)
add('Body','Metal',*tube([(0,.82,.905),(0,1.50,.785)],.022,12),60,mirror=False)
# ---- ручка, зеркала, дворник ----
rim=RIM['door'][1]; bowl(rim,(1,0,0),.018,'Black',shrink=.95)
mirror((.955,-.545,.920),.085,.046,(.665,-.660,.735),mat='Paint')
for a,b in(((.05,-1.110,.758),(-.44,-.900,.765)),): add('Body','Black',*tube([a,(a[0]*.6+b[0]*.4,a[1]+.030,a[2]+.026),b],.0055,6),60,mirror=False)
# ---- колёса, ниши, днище ----
wheel('F',(0,*FC),.323,.700,.980,.920,.256,.968,math.radians(90),spokes=5,hw=.44,ri=.080,hub=.045,mat='Rim',bolts=0); wheel('R',(0,*RC),.357,.640,.990,.930,.286,.978,math.radians(90),spokes=5,hw=.44,ri=.085,hub=.045,mat='Rim',bolts=0)
for c,rad in((FC,body.RF_+.005),(RC,body.RR_+.005)): arch((0,*c),rad,.56,.950,(-.10,math.pi+.10))
for P in([(0,-2.24,.180),(.45,-2.08,.180),(.45,1.92,.180),(0,1.92,.180)],[(.45,-.75,.180),(.900,-.75,.180),(.900,1.12,.180),(.45,1.12,.180)],[(.45,-2.08,.180),(.70,-1.86,.184),(.84,-1.52,.190),(.45,-1.52,.180)],[(0,1.92,.180),(.45,1.92,.180),(.45,2.10,.200),(0,2.16,.200)],[(.45,1.86,.222),(.86,1.86,.222),(.76,2.00,.214),(.45,2.08,.200)]): plate('Body','Black',P,up=(0,0,-1))
# ---- салон ----
ST=cabin(at,dy=-.250,dz=-.122,w=.590,front=-.86,back=.34,shelf=(.36,.62),belt=.735,bench=False,seats='Red',wall=(None,.52),roof=1.015,mir=-.275,cx=.31,floor=.195,inset=.050)
ORG={'Wheel_F':(0,*FC),'Wheel_R':(0,*RC),'SteeringWheel':ST}
