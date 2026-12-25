# Начинка английского гибрида: пасть, фары-«галочки», чёрная скула, лента фонаря, труба, заборник на крыше, диски, салон.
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
zt=lambda x,y:float(at((x,y,.40),(0,0,1))[2]); xs=lambda y,z:float(at((.10,y,z),(1,0,0))[0])
# ---- пасть, губа ----
rim=RIM['bump'][1]; bowl(rim,(.10,-1,0),.10,'Black',shrink=.96); mesh(rim,np.linspace(.245,.385,7),np.linspace(.04,.50,16),.034,.60,x0=.02)
L_=[]
for x in np.linspace(0,.79,15):
    y=fy(x,.200); L_.append([(x,y+.05,.196),(x,y-.030,.186),(x,y-.040,.178),(x,y-.028,.166),(x,y+.05,.162)])
add('Body','Black',*outward(*grid(L_),(.4,-1.9,.178)),40)
# ---- фары ----
rim=RIM['fend'][1]; dL=(.25,-.60,.76); bowl(rim,dL,.050,'Black',shrink=.94)
c=(.745,-1.700,zt(.745,-1.700)-.020); drum(c,(.20,-.85,.48),.030,.05,22)
P=[(.525,-1.925),(.610,-1.900),(.690,-1.830),(.765,-1.735),(.805,-1.630)]; P=body.sm(P,4); add('Body','Light',*tube([(x,y,zt(x,y)-.008) for x,y in P],.0060,8),60)
for u in np.linspace(.15,.85,4):
    x=.560+.120*u; y=-1.850+.110*u; add('Body','Chrome',*box((x,y,zt(x,y)-.016),(.018,.010,.004),.002),30)
cover(rim,dL,'GlassLight',bulge=.003,off=.001)
# ---- чёрная вставка в борту: повторяет форму скулы ----
Y=np.linspace(-.775,.700,30); R=[]
for u in np.linspace(.04,.96,9): R.append([(xs(y,float(body.YD(y))+(float(body.YU(y))-float(body.YD(y)))*u)+.003,y,float(body.YD(y))+(float(body.YU(y))-float(body.YD(y)))*u) for y in Y])
add('Body','Black',*outward(*grid(R),(0,0,.45)),45)
# ---- корма: полость, лента фонаря, труба ----
rim=RIM['op']; bowl(rim,(0,1,0),.12,'Black',shrink=1.,mirror=False); mesh(rim,np.linspace(.480,.600,6),np.linspace(.05,.66,14),.055,.68,sg=1)
O=[(x,z) for x,z in body.op[::-1] if z>.36 and x>.05]; add('Body','Taillight',*tube([(x*.985,ry(x,z)-.006,z-.006*(z>.6)) for x,z in O],.0105,8),60)
z=.440; x0=0; y=ry(0.004,z); lathe((0,y,z),(0,1,0),[(-.20,.052),(.010,.060),(.018,.058),(.014,.050),(-.12,.048)],30,mat='Pipe',mirror=False); lathe((0,y,z),(0,1,0),[(-.12,.048),(-.12,.0005)],30,mat='Black',mirror=False)
add('Body','Plate',*box((.300,ry(.300,.430)-.030,.430),(.14,.004,.045),.002),20,mirror=False)
for x in(.22,.36,.50): add('Body','Black',*box((x,ry(x,.25)-.050,.245),(.005,.090,.070),.002),20)
# ---- заборник на крыше ----
ZD=lambda x,y:float(body.ROOF(np.array([y]))[0])-.13*x*x
R=[]
for y,w,h in((.05,.120,.026),(.12,.128,.036),(.30,.120,.036),(.60,.095,.028),(.90,.060,.010)): R.append([(w*math.cos(a),y,ZD(w*math.cos(a),y)-.006+(h+.006)*math.sin(a)**.8) for a in np.linspace(0,math.pi,13)])
add('Body','Black',*outward(*grid(R),(0,.4,1.0)),50,mirror=False); q=R[0]; add('Body','RimDark',*outward([(x*.92,y+.004,z-.003) for x,y,z in q],[tuple(range(len(q)))],(0,1,1.1)),20,mirror=False)
# ---- мотор под стеклом ----
rim=RIM['mid'][1]; bowl(rim,(0,0,1),.150,'Black',shrink=1.); sl=-.27
R=[[(x,y,zz+(y-1.0)*sl) for y in(.66,.70,1.20,1.24)] for x,zz in((.040,.840),(.055,.915),(.130,.925),(.180,.900),(.190,.830))]; add('Body','Metal',*outward(*grid(R),(.11,1.0,.85)),40)
for y in np.linspace(.74,1.16,6): add('Body','RimDark',*tube([(.190,y,.870+(y-1.0)*sl),(.225,y,.875+(y-1.0)*sl),(.250,y,.820+(y-1.0)*sl)],.014,10),60)
# ---- ручка, зеркала, дворник ----
rim=RIM['door'][1]; bowl(rim,(1,0,0),.018,'Black',shrink=.95)
mirror((.935,-.590,.880),.088,.050,(.720,-.690,.775),mat='Paint')
for a,b in(((.05,-1.240,.782),(-.46,-1.090,.785)),): add('Body','Black',*tube([a,(a[0]*.6+b[0]*.4,a[1]+.030,a[2]+.026),b],.0055,6),60,mirror=False)
# ---- колёса, ниши, днище ----
wheel('F',(0,*FC),.323,.690,.955,.898,.256,.944,math.radians(90),spokes=10,hw=.34,ri=.080,hub=.045,mat='RimDark',bolts=0); wheel('R',(0,*RC),.348,.630,.962,.902,.278,.950,math.radians(90),spokes=10,hw=.34,ri=.085,hub=.045,mat='RimDark',bolts=0)
for c,rad in((FC,body.RF_+.005),(RC,body.RR_+.005)): arch((0,*c),rad,.56,.925,(-.10,math.pi+.10))
for P in([(0,-2.16,.180),(.45,-2.06,.180),(.45,1.88,.180),(0,1.88,.180)],[(.45,-.82,.180),(.875,-.82,.180),(.875,1.09,.180),(.45,1.09,.180)],[(.45,-2.06,.180),(.68,-1.90,.184),(.82,-1.57,.190),(.45,-1.57,.180)],[(0,1.88,.180),(.45,1.88,.180),(.45,2.03,.200),(0,2.08,.200)],[(.45,1.82,.222),(.84,1.82,.222),(.74,1.95,.214),(.45,2.01,.200)]): plate('Body','Black',P,up=(0,0,-1))
# ---- салон ----
ST=cabin(at,dy=-.330,dz=-.118,w=.640,front=-.98,back=.26,shelf=(.30,.54),belt=.745,bench=False,wall=(None,.42),roof=1.050,mir=-.260,cx=.33,floor=.195,inset=.055)
ORG={'Wheel_F':(0,*FC),'Wheel_R':(0,*RC),'SteeringWheel':ST}
