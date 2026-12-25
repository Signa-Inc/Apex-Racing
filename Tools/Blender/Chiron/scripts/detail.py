# Начинка гиперкара: щит решётки, фары из четырёх огней, дуга борта, световая балка, труба, крышка мотора, диски, салон.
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
zt=lambda x,y:float(at((x,y,.5),(0,0,1))[2]); xs=lambda y,z:float(at((.10,y,z),(1,0,0))[0])
# ---- решётка-щит в хромированной раме, заборники, губа ----
rim=RIM['gril']; bowl(rim,(0,-1,0),.07,'Black',shrink=1.,mirror=False); GP=rim[0]
for z in np.linspace(.250,.665,14):
    w=GP[abs(GP[:,2]-z)<.03][:,0].max()-.006; X=np.linspace(-w,w,9); add('Body','Black',*outward(*grid([[(x,fy(abs(x),z)+q,z+dz) for x in X] for q,dz in((.055,.003),(.026,.0025),(.024,0),(.026,-.0025),(.055,-.003))]),(0,0,z)),40,mirror=False)
for x in np.linspace(0,.17,7):
    q=GP[abs(abs(GP[:,0])-x)<.03][:,2]; Z=np.linspace(q.min()+.008,q.max()-.008,9); add('Body','RimDark',*tube([(x,fy(x,z)+.034,z) for z in Z],.0028,5),40,mirror=x>0)
q=rim[0]; add('Body','Chrome',*tube([(p[0],p[1]-.004,p[2]) for p in list(q)+list(q[:2])],.011,8),60,mirror=False)
rim=RIM['bump'][2]; bowl(rim,(.35,-.93,0),.10,'Black',shrink=.97)
for z in(.385,.440): wrap(at,(.25,-1.62),28,76,lambda u:z-.004,lambda u:z+.004,'Black',off=-.020,g=-1,nx=9,inset=.03)
L_=[]
for x in np.linspace(0,.80,15):
    y=fy(x,.200); L_.append([(x,y+.05,.194),(x,y-.022,.184),(x,y-.028,.176),(x,y-.020,.166),(x,y+.05,.162)])
add('Body','Black',*outward(*grid(L_),(.4,-1.9,.178)),40)
add('Body','Plate',*box((0,fy(0,.27)-.030,.250),(.15,.004,.032),.002),20,mirror=False)
# ---- фары: четыре квадратных огня ----
rim=RIM['bump'][1]; bowl(rim,(.45,-.89,.10),.050,'Black',shrink=.95)
for x in(.560,.640,.718,.790):
    z=.652-.030*(x-.5); y=fy(x,z)+.018; a=.030; h=.019; sl=.40+.55*(x-.5)
    fr=[(x+u*a,y+u*a*sl,z+w*h) for u,w in((-1,-.7),(-.8,-1),(.8,-1),(1,-.7),(1,.7),(.8,1),(-.8,1),(-1,.7))]
    add('Body','Chrome',*tube(fr+fr[:2],.0035,6),60); add('Body','Light',*outward(fr,[tuple(range(8))],(x,y+1,z)),20)
cover(rim,(.45,-.89,.10),'GlassLight',bulge=.004,off=.001)
# ---- дуга на борту: от стойки по крыше, вокруг двери и к переднему колесу ----
C_=[(-.640,.930),(-.470,1.000),(-.300,1.052),(-.100,1.094),(.100,1.111),(.300,1.108),(.480,1.090),(.620,1.045),(.735,.970),(.795,.890),(.808,.810),(.770,.720),(.680,.620),(.560,.525),(.400,.440),(.200,.380),(-.050,.342),(-.350,.318),(-.650,.304),(-.940,.296)]
C_=body.sm(C_,5); add('Body','Chrome',*tube([(xs(y,z)+.002,y,z) for y,z in C_],.0125,8),60)
# ---- корма: ниша, световая балка во всю ширину, решётка ----
rim=RIM['op']; bowl(rim,(0,1,0),.12,'Black',shrink=1.,mirror=False); q=rim[0]; add('Body','Chrome',*tube([(p[0],p[1]-.003,p[2]) for p in list(q)+list(q[:2])],.006,8),60,mirror=False)
mesh(rim,np.linspace(.430,.590,7),np.linspace(.05,.70,14),.050,.74,sg=1)
X=np.linspace(-.765,.765,31); yb=lambda x:2.196-.24*x*x-.06*x**4
R=[[(x,yb(x)-dy,.672+dz) for x in X] for dy,dz in((.075,.030),(.006,.026),(.0,.018),(.0,-.018),(.006,-.026),(.075,-.030))]; add('Body','Chrome',*outward(*grid(R),(0,2.0,.672)),40,mirror=False)
R=[[(x,yb(x)+dy,.672+dz) for x in X[1:-1]] for dy,dz in((-.004,.011),(.004,.009),(.004,-.009),(-.004,-.011))]; add('Body','Taillight',*outward(*grid(R),(0,2.0,.672)),40,mirror=False)
add('Body','Plate',*box((0,yb(0)-.055,.500),(.26,.004,.055),.002),20,mirror=False)
x,z,R=body.X1; y=ry(x,z); lathe((x,y,z),(0,1,0),[(-.30,R*.82),(.040,R*.94),(.048,R*.91),(.044,R*.82),(-.12,R*.80)],28,mat='Pipe'); lathe((x,y,z),(0,1,0),[(-.12,R*.80),(-.12,.0005)],28,mat='Black')
for x in(.30,.46,.62): add('Body','Black',*box((x,ry(x,.26)-.050,.250),(.005,.070,.075),.002),20)
# ---- крышка мотора: жалюзи и гребень ----
ZD=lambda x,y:float(body.ROOF(np.array([y]))[0])-.11*x*x
rim=RIM['deck'][1]; bowl(rim,(0,0,1),.060,'Black',shrink=1.)
for y in np.linspace(1.095,1.325,6):
    X=np.linspace(.085,.355+.05*(y-1.05)/.28,6); add('Body','RimDark',*outward(*grid([[(x,y+dy,ZD(x,y)+dz) for x in X] for dy,dz in((-.016,-.030),(-.018,-.018),(.014,-.004),(.018,-.010),(.006,-.030))]),(.22,y,.9)),40)
Y=np.linspace(-.30,2.06,26); R=[[(sx*w,y,zt(0.004,y)+h) for y in Y] for sx,w,h in((-1,.020,-.004),(-1,.006,.010),(1,.006,.010),(1,.020,-.004))]; add('Body','Black',*outward(*grid(R),(0,.9,.9)),40,mirror=False)
# ---- ручки, зеркала, дворники ----
rim=RIM['door'][1]; bowl(rim,(1,0,0),.018,'Black',shrink=.95); c=rim[0].mean(0); add('Body','Paint',*box((c[0]-.001,c[1],c[2]+.004),(.008,.074,.008),.005),35)
mirror((1.000,-.585,.985),.092,.052,(.850,-.665,.880),mat='Black')
for a,b in(((.06,-1.150,.900),(-.56,-1.035,.905)),((.58,-1.050,.888),(.02,-1.095,.925))): add('Body','Black',*tube([a,(a[0]*.6+b[0]*.4,a[1]+.016,a[2]+.018),b],.0055,6),60,mirror=False)
# ---- колёса, ниши, днище ----
wheel('F',(0,*FC),.365,.700,.997,.935,.290,.986,math.radians(90),spokes=8,hw=.30,ri=.088,hub=.050,mat='Rim',bolts=0); wheel('R',(0,*RC),.365,.660,1.003,.935,.290,.990,math.radians(90),spokes=8,hw=.30,ri=.088,hub=.050,mat='Rim',bolts=0)
for c,rad in((FC,body.RF_+.005),(RC,body.RR_+.005)): arch((0,*c),rad,.56,.975,(-.10,math.pi+.10))
for P in([(0,-2.10,.180),(.55,-1.96,.180),(.55,1.84,.180),(0,1.84,.180)],[(.55,-.98,.180),(.930,-.98,.180),(.930,1.00,.180),(.55,1.00,.180)],[(.55,-1.96,.180),(.76,-1.86,.182),(.90,-1.76,.186),(.55,-1.76,.180)],[(0,1.84,.180),(.55,1.84,.180),(.55,1.98,.206),(0,2.04,.206)],[(.55,1.76,.226),(.90,1.76,.226),(.80,1.90,.222),(.55,1.98,.206)]): plate('Body','Black',P,up=(0,0,-1))
# ---- салон: два кресла, за ними переборка ----
ST=cabin(at,dy=-.330,dz=-.085,w=.715,front=-1.00,back=.30,shelf=(.36,.70),belt=.830,bench=False,wall=(None,.62),roof=1.100,mir=-.335,floor=.205,inset=.060)
ORG={'Wheel_F':(0,*FC),'Wheel_R':(0,*RC),'SteeringWheel':ST}
