# Начинка купе: радиатор, каплевидные фары с тремя линзами, фонари из трёх кругов, труба, чёрное антикрыло, жабры, диски, салон.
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
# ---- рот с радиатором, сплиттер, каналы ----
rim=RIM['gril']; bowl(rim,(0,-1,0),.10,'Black',shrink=1.,mirror=False); mesh(rim,np.linspace(.225,.360,8),(.12,.25),.050,.38)
rim=RIM['bump'][2]; bowl(rim,(.3,-.95,0),.07,'Black',shrink=.97); mesh(rim,np.linspace(.245,.360,7),(),.025,.68) if 0 else None
L_=[]
for x in np.linspace(0,.80,15):
    y=fy(x,.190); L_.append([(x,y+.05,.188),(x,y-.034,.178),(x,y-.040,.170),(x,y-.030,.160),(x,y+.05,.156)])
add('Body','Black',*outward(*grid(L_),(.4,-1.9,.172)),40)
add('Body','Plate',*box((0,fy(0,.43)-.006,.432),(.26,.004,.042),.002),20,mirror=False)
for x in(.415,): y=fy(x,.29); add('Body','Black',*box((x,y-.004,.285),(.014,.050,.105),.004),30)
# ---- фары ----
rim=RIM['bump'][1]; bowl(rim,(.42,-.80,.42),.055,'Black',shrink=.95)
for x,z,R in((.555,.548,.038),(.650,.560,.038),(.735,.575,.032)):
    y=fy(x,z)+.040; drum((x,y,z),(.18,-1,.22),R,.06,28); lathe((x,y+.004,z),(.18,-1,.22),[(-.02,R*1.12),(.010,R*1.14),(.012,R*1.02),(-.02,R)],28,mat='Chrome')
cover(rim,(.42,-.80,.42),'GlassLight',bulge=.004,off=.001)
# ---- капотные ноздри ----
rim=RIM['hood'][1]; bowl(rim,(0,0,1),.035,'Black',shrink=.95)
# ---- корма ----
rim=RIM['tail'][1]; bowl(rim,(.30,.95,.05),.024,'Black',shrink=.97)
for k,(x,z,R) in enumerate(((.570,.786,.030),(.655,.784,.034),(.742,.782,.032))):
    y=ry(x,z)-.006; dd=(.10+.45*(x-.45),1,.05); M='GlassOrange' if k==0 else 'Taillight'
    lathe((x,y,z),dd,[(-.03,R*.98),(.002,R),(.004,R*.96),(.001,R*.92)],26,mat='Chrome'); lathe((x,y,z),dd,[(.001,R*.92),(.007,R*.6),(.009,.0005)],26,mat=M,ang=60)
rim=RIM['rb'][1]; bowl(rim,(.45,.9,0),.05,'Black',shrink=.97)
rim=RIM['plate']; bowl(rim,(0,1,0),.026,'Black',shrink=1.,mirror=False); y=float(rim[0][:,1].min()); add('Body','Plate',*box((0,y-.010,.478),(.17,.004,.055),.002),20,mirror=False)
strip(ry,1,.420,.580,.520,.552,'GlassRed',.003,nx=5)
x,z,R=body.X1; y=ry(x,z); lathe((x,y,z),(.03,1,0),[(-.30,R*.82),(.050,R*.94),(.058,R*.91),(.054,R*.82),(-.12,R*.80)],28,mat='Pipe'); lathe((x,y,z),(.03,1,0),[(-.12,R*.80),(-.12,.0005)],28,mat='Black')
for x in(.12,.26): add('Body','Black',*box((x,ry(x,.27)-.040,.255),(.005,.060,.070),.002),20)
# ---- антикрыло: перо с опущенными концами, стойки ----
zt=lambda x,y:float(at((x,y,.5),(0,0,1))[2])
CH=[(0,0),(.012,.010),(.06,.018),(.13,.018),(.19,.024),(.232,.038),(.238,.034),(.222,.018),(.16,.000),(.09,-.007),(.04,-.008),(.012,-.006)]
def rib(x): g=max(0,(x-.46)/.38); return [(x,1.850+c-.02*g,1.098+h-.110*g**1.6) for c,h in CH]
R=[rib(x) for x in(0,.2,.36,.46,.54,.62,.70,.77,.84)]; V,F=grid(R,True); add('Wing','Black',*outward(V,F,(.42,1.95,1.08)),45); add('Wing','Black',R[-1],[tuple(range(len(CH)))],20); add('Wing','Black',R[-1],[tuple(range(len(CH)))[::-1]],20)
for x in(.450,): add('Wing','Black',*outward(*grid([[(x+.010*k,1.760,zt(x,1.76)-.004),(x+.016*k,1.86,zt(x,1.86)-.006),(x+.016*k,1.92,zt(x,1.92)-.006),(x+.010*k,1.985,1.098),(x+.010*k,1.880,1.098)] for k in(-1,1)],True),(x,1.87,1.0)),30)
# ---- ручки, зеркала, дворники ----
rim=RIM['door'][1]; bowl(rim,(1,0,0),.018,'Black',shrink=.95); c=rim[0].mean(0); add('Body','Paint',*box((c[0]-.001,c[1],c[2]+.005),(.008,.070,.009),.005),35)
mirror((.830,-.330,.905),.088,.056,(.690,-.395,.835))
for a,b in(((.08,-.745,.830),(-.48,-.665,.835)),((.50,-.680,.822),(.02,-.690,.855))): add('Body','Black',*tube([a,(a[0]*.6+b[0]*.4,a[1]+.016,a[2]+.018),b],.0055,6),60,mirror=False)
# ---- колёса, ниши, днище ----
wheel('F',(0,*FC),.327,.625,.895,.834,.250,.884,math.radians(90),spokes=5,hw=.34,ri=.085,hub=.046,mat='Rim',bolts=0); wheel('R',(0,*RC),.345,.640,.957,.888,.264,.944,math.radians(90),spokes=5,hw=.36,ri=.085,hub=.046,mat='Rim',bolts=0)
arch((0,*FC),body.RF_+.005,.50,.872,(-.10,math.pi+.10)); arch((0,*RC),body.RR_+.005,.50,.935,(-.10,math.pi+.10))
for P in([(0,-2.06,.172),(.50,-1.96,.172),(.50,1.62,.172),(0,1.62,.172)],[(.50,-.90,.174),(.840,-.90,.174),(.850,.77,.174),(.50,.77,.174)],[(.50,-1.96,.172),(.70,-1.86,.174),(.82,-1.65,.178),(.50,-1.65,.172)],[(0,1.62,.172),(.50,1.62,.172),(.50,1.92,.206),(0,1.98,.206)],[(.50,1.52,.222),(.86,1.52,.222),(.76,1.80,.218),(.50,1.92,.206)]): plate('Body','Black',P,up=(0,0,-1))
# ---- салон ----
ST=cabin(at,dy=-.015,dz=-.070,w=.640,front=-.72,back=.52,shelf=(.95,1.40),belt=.805,wall=(None,.88),roof=1.115,mir=-.055,floor=.205,inset=.034)
ORG={'Wheel_F':(0,*FC),'Wheel_R':(0,*RC),'SteeringWheel':ST}
