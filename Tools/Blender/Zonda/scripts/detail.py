# Начинка итальянского гиперкара: пасть, капли фар, антикрыло, четыре трубы, круглые фонари, мотор под стеклом, диски, салон.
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
zt=lambda x,y:float(at((x,y,.30 if y<-1.4 else .45),(0,0,1))[2])
# ---- пасть, боковые каналы, губа ----
rim=RIM['bump'][1]; bowl(rim,(.10,-1,0),.10,'Black',shrink=.96); mesh(rim,np.linspace(.212,.282,5),np.linspace(.04,.47,14),.030,.53,x0=.02)
rim=RIM['bump'][2]; bowl(rim,(.25,-1,0),.09,'Black',shrink=.92)
L_=[]
for x in np.linspace(0,.80,16):
    y=fy(x,.175)+.010; L_.append([(x,y+.05,.170),(x,y-.045,.158),(x,y-.057,.150),(x,y-.043,.139),(x,y+.05,.134)])
add('Body','Black',*outward(*grid(L_),(.4,-1.85,.15)),40)
for z,x0,x1 in((.285,.755,.890),(.215,.770,.905)):      # лопатки по углам
    add('Body','Black',*box(((x0+x1)/2,-1.600+.05*(z<.25),z),((x1-x0)/2,.075,.006),.002),25)
# ---- капли фар: чёрное дно, две линзы, стекло ----
for i,E in((1,body.E1),(2,body.E2)):
    rim=RIM['fend'][i]; dL=(.12,-.70,.70); bowl(rim,dL,.055,'Black',shrink=.90)
    cx,cy=np.mean([p[0] for p in E]),np.mean([p[1] for p in E]); c=(cx-.002,cy+.012,zt(cx,cy+.012)-.020); drum(c,(.10,-.86,.50),.031,.045,24)
    q=(cx+.012,cy-.070,zt(cx+.012,cy-.070)-.016); drum(q,(.10,-.86,.50),.015,.03,16)
    cover(rim,dL,'GlassLight',bulge=.003,off=.001)
# ---- хребет капота: воздухозаборники у стекла, петли ----
for x in(.17,.30):
    y=-1.360+.35*x; add('Body','Black',*box((x,y,zt(x,y)+.001),(.050,.028,.004),.0015),20)
# ---- корма ----
rim=RIM['op']; bowl(rim,(0,1,0),.13,'Black',shrink=1.,mirror=False); mesh(rim,np.linspace(.300,.455,7),np.linspace(.05,.62,13),.055,.64,sg=1)
for k,(x,z) in enumerate(body.LZ):
    rim=RIM['tail'][1+k]; y=ry(x,z+.045); bowl(rim,(0,1,0),.05,'Black',shrink=.97); lathe((x,y-.016,z),(0,1,0),[(-.02,.030),(.004,.030),(.008,.024)],24,mat='Chrome'); lathe((x,y-.016,z),(0,1,0),[(.006,.0245),(.013,.015),(.015,.0005)],24,mat='Taillight' if k<2 else 'GlassOrange')
yc=ry(.30,.5)
lathe((0,yc-.035,.395),(0,1,0),[(-.06,.118),(.030,.118),(.038,.112),(.030,.104),(-.06,.102)],36,mat='Metal',mirror=False); lathe((0,yc-.035,.395),(0,1,0),[(-.004,.104),(-.004,.0005)],36,mat='Black',mirror=False)
for x,z in((.044,.439),(.044,.351)):
    lathe((x,yc,z),(0,1,0),[(-.16,.034),(.020,.038),(.027,.036),(.022,.031),(-.10,.029)],24,mat='Pipe'); lathe((x,yc,z),(0,1,0),[(-.10,.029),(-.10,.0005)],20,mat='Black')
add('Body','Plate',*box((.330,yc-.030,.330),(.13,.004,.038),.002),20,mirror=False)
for x in(.20,.36,.52,.68): add('Body','Black',*box((x,ry(min(x,.6),.21)-.030,.185),(.004,.105,.062),.002),20)
R=[]
for x in np.linspace(0,.80,14): R.append([(x,2.02,.182),(x,2.120,.186),(x,2.140,.176),(x,2.120,.168),(x,2.02,.166)])
add('Body','Black',*outward(*grid(R),(.4,2.05,.175)),40)
# ---- антикрыло: плоскость с профилем, стойки, пластины ----
af=[(-.130,.000),(-.118,.013),(-.07,.024),(.00,.030),(.07,.040),(.128,.060),(.132,.057),(.07,.026),(.00,.008),(-.07,-.004),(-.118,-.008)]
R=[[(x,2.000+a,.880-.035*(1-abs(x)/.80)**2+h) for a,h in af+af[:1]] for x in np.linspace(-.80,.80,25)]; add('Body','Black',*outward(*grid(R),(0,2.0,.885)),35,mirror=False)
P=[(1.840,.850),(1.865,.950),(2.175,.975),(2.165,.900),(2.080,.800),(1.980,.700),(1.935,.690),(1.930,.790)]
extr('Body','Black',P,.795,.803,mirror=True)
P=[(1.900,.870),(2.020,.880),(1.955,.72),(1.900,.520),(1.800,.520),(1.850,.72)]
extr('Body','Metal',P,.255,.264,mirror=True)
# ---- заборник на крыше и киль ----
ZD=lambda x,y:float(body.ROOF(np.array([y]))[0])-.36*x*x
R=[]
for y,w,h in((-.21,.150,.030),(-.14,.158,.038),(.05,.150,.040),(.30,.120,.036),(.55,.080,.030),(.80,.035,.020)): R.append([(w*math.cos(a),y,ZD(w*math.cos(a),y)-.006+(h+.006)*math.sin(a)**.8) for a in np.linspace(0,math.pi,13)])
add('Body','Paint',*outward(*grid(R),(0,.2,.90)),50,mirror=False); q=R[0]; add('Body','Black',*outward([(x*.92,y+.004,z-.003) for x,y,z in q],[tuple(range(len(q)))],(0,.8,.98)),20,mirror=False)
# ---- мотор под стеклом ----
rim=RIM['mid'][1]; bowl(rim,(0,0,1),.140,'Black',shrink=1.); sl=-.30
R=[[(x,y,zz+(y-.75)*sl) for y in(.50,.54,.92,.96)] for x,zz in((.036,.690),(.048,.760),(.105,.768),(.145,.748),(.155,.690))]; add('Body','Metal',*outward(*grid(R),(.09,.75,.70)),40)
for y in np.linspace(.56,.90,6): add('Body','Pipe',*tube([(.150,y,.712+(y-.75)*sl),(.180,y,.716+(y-.75)*sl),(.196,y,.670+(y-.75)*sl)],.012,10),60)
# ---- ручка, зеркала на ножках, дворник ----
rim=RIM['door'][1]; bowl(rim,(1,0,0),.018,'Black',shrink=.95)
mirror((.800,-.900,.835),.080,.048,(.715,-.960,zt(.715,-.960)-.004),mat='Paint')
for a,b in(((.02,-1.195,.655),(-.44,-.955,.690)),): add('Body','Black',*tube([a,(a[0]*.6+b[0]*.4,a[1]+.045,a[2]+.030),b],.0055,6),60,mirror=False)
# ---- колёса, ниши, днище ----
wheel('F',(0,*FC),.297,.630,.866,.808,.236,.855,math.radians(90),spokes=7,hw=.40,ri=.075,hub=.043,mat='RimDark',bolts=0); wheel('R',(0,*RC),.318,.590,.898,.838,.254,.886,math.radians(90),spokes=7,hw=.40,ri=.080,hub=.043,mat='RimDark',bolts=0)
for c,rad,x1 in((FC,body.RF_+.005,.840),(RC,body.RR_+.005,.870)): arch((0,*c),rad,.62,x1,(-.10,math.pi+.10))
for P in([(0,-1.98,.150),(.45,-1.88,.150),(.45,1.70,.150),(0,1.70,.150)],[(.45,-.78,.150),(.770,-.78,.150),(.790,.98,.150),(.45,.98,.150)],[(.45,-1.88,.150),(.62,-1.76,.154),(.76,-1.50,.160),(.45,-1.50,.150)],[(0,1.70,.150),(.45,1.70,.150),(.45,1.88,.170),(0,1.93,.170)],[(.45,1.66,.190),(.80,1.66,.190),(.72,1.80,.182),(.45,1.86,.170)]): plate('Body','Black',P,up=(0,0,-1))
# ---- салон ----
ST=cabin(at,dy=-.300,dz=-.250,w=.450,front=-.80,back=.12,shelf=(.16,.38),belt=.650,bench=False,wall=(None,.30),roof=.930,mir=-.420,cx=.27,floor=.165,inset=.050)
ORG={'Wheel_F':(0,*FC),'Wheel_R':(0,*RC),'SteeringWheel':ST}
