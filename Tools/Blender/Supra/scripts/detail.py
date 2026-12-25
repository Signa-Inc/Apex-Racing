# Начинка купе: радиатор, каплевидные фары с тремя линзами, фонари из четырёх кругов, трубы, антикрыло-дуга, диски, салон.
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
# ---- рот с радиатором, губа ----
rim=RIM['gril']; bowl(rim,(0,-1,0),.10,'Black',shrink=1.,mirror=False); mesh(rim,np.linspace(.240,.345,7),(.14,.28),.050,.40); mesh(rim,(.375,),(),.012,.44)
L_=[]
for x in np.linspace(0,.78,14):
    y=fy(x,.200); L_.append([(x,y+.05,.192),(x,y-.020,.182),(x,y-.026,.174),(x,y-.018,.166),(x,y+.05,.162)])
add('Body','Black',*outward(*grid(L_),(.4,-1.9,.175)),40)
add('Body','Plate',*box((0,fy(0,.46)-.006,.462),(.26,.004,.048),.002),20,mirror=False)
# ---- фары: три линзы под общим стеклом ----
rim=RIM['bump'][1]; bowl(rim,(.42,-.88,.22),.060,'Black',shrink=.95)
for x,z,R in((.484,.618,.047),(.592,.610,.041),(.682,.606,.032)):
    y=fy(x,z)+.034; drum((x,y,z),(.14,-1,.10),R,.06,28); lathe((x,y+.004,z),(.14,-1,.10),[(-.02,R*1.12),(.010,R*1.14),(.012,R*1.02),(-.02,R)],28,mat='Chrome')
cover(rim,(.42,-.88,.22),'GlassLight',bulge=.004,off=.001)
rim=RIM['bump'][3]; bowl(rim,(.4,-.92,0),.012,'Black',shrink=.97); cover(rim,(.4,-.92,0),'GlassOrange',bulge=.004,off=-.001)
rim=RIM['bump'][2]; bowl(rim,(.4,-.91,0),.08,'Black',shrink=.97)
# ---- корма: по четыре круга в овале ----
rim=RIM['tail'][1]; bowl(rim,(.25,.97,.05),.028,'Black',shrink=.97)
for k,(x,z,R) in enumerate(((.285,.772,.050),(.405,.772,.054),(.525,.772,.054),(.635,.772,.046))):
    y=ry(x,z)-.008; d=(.05+.35*(x-.28),1,.05); M='GlassOrange' if k==0 else 'Taillight'
    lathe((x,y,z),d,[(-.03,R*.98),(.002,R),(.004,R*.96),(.001,R*.92)],26,mat='Chrome'); lathe((x,y,z),d,[(.001,R*.92),(.007,R*.6),(.009,.0005)],26,mat=M,ang=60)
cover(rim,(.25,.97,.05),'GlassRed',bulge=.004,off=.001) if 0 else None
rim=RIM['plate']; bowl(rim,(0,1,0),.016,'Paint',shrink=1.,mirror=False); y=float(rim[0][:,1].min()); add('Body','Plate',*box((0,y-.006,.500),(.26,.004,.055),.002),20,mirror=False)
x,z,R=body.X1; y=ry(x,z); lathe((x,y,z),(.03,1,0),[(-.30,R*.82),(.050,R*.94),(.058,R*.91),(.054,R*.82),(-.12,R*.80)],28,mat='Pipe'); lathe((x,y,z),(.03,1,0),[(-.12,R*.80),(-.12,.0005)],28,mat='Black')
for x in(.10,.24): add('Body','Black',*box((x,ry(x,.27)-.040,.262),(.005,.060,.070),.002),20)
# ---- антикрыло дугой: перо и ноги одним куском ----
zt=lambda x,y:float(at((x,y,.5),(0,0,1))[2])
CH=[(0,0),(.012,.012),(.06,.022),(.12,.024),(.17,.032),(.205,.046),(.212,.042),(.196,.022),(.14,.002),(.08,-.006),(.035,-.007),(.012,-.006)]
R=[]
for x in(0,.18,.36,.48,.54,.585,.620,.650,.668):
    u=min(1,max(0,(x-.46)/.208)); g=u**1.7; z0=1.150+.012*(1-(x/.5)**2)*(x<.5); lo=zt(min(x,.66),1.90)-.012; zz=z0*(1-g)+lo*g; y0=1.985-.05*x*x-.115*g
    R.append([(x-(.30*h*u),y0+c*(1+.25*g),zz+h*(1+.3*u)) for c,h in CH])
V,F=grid(R,True); add('Wing','Paint',*outward(V,F,(.3,2.05,1.10)),45); add('Wing','Paint',R[-1],[tuple(range(len(CH)))],20); add('Wing','Paint',R[-1],[tuple(range(len(CH)))[::-1]],20)
# ---- ручки, зеркала, дворники ----
rim=RIM['door'][1]; bowl(rim,(1,0,0),.018,'Black',shrink=.95); c=rim[0].mean(0); add('Body','Paint',*box((c[0]-.001,c[1],c[2]+.005),(.008,.078,.010),.005),35)
mirror((.885,-.345,.965),.092,.058,(.745,-.410,.905))
for a,b in(((.08,-.835,.900),(-.54,-.745,.905)),((.57,-.755,.892),(.02,-.780,.925))): add('Body','Black',*tube([a,(a[0]*.6+b[0]*.4,a[1]+.016,a[2]+.018),b],.0055,6),60,mirror=False)
# ---- колёса, ниши, днище ----
wheel('F',(0,*FC),.355,.630,.892,.830,.275,.880,math.radians(90),spokes=5,hw=.36,ri=.085,hub=.046,mat='Rim',bolts=0); wheel('R',(0,*RC),.355,.630,.908,.842,.275,.896,math.radians(90),spokes=5,hw=.36,ri=.085,hub=.046,mat='Rim',bolts=0)
for c,rad in((FC,body.RF_+.005),(RC,body.RR_+.005)): arch((0,*c),rad,.52,.872,(-.10,math.pi+.10))
for P in([(0,-2.15,.178),(.50,-2.05,.178),(.50,1.72,.178),(0,1.72,.178)],[(.50,-.90,.180),(.860,-.90,.180),(.860,.86,.180),(.50,.86,.180)],[(.50,-2.05,.178),(.70,-1.93,.180),(.82,-1.70,.184),(.50,-1.70,.178)],[(0,1.72,.178),(.50,1.72,.178),(.50,2.02,.212),(0,2.08,.212)],[(.50,1.62,.226),(.80,1.62,.226),(.72,1.88,.222),(.50,2.02,.212)]): plate('Body','Black',P,up=(0,0,-1))
# ---- салон ----
ST=cabin(at,dy=.000,dz=-.010,w=.690,front=-.80,back=.58,shelf=(1.05,1.52),belt=.890,wall=(None,.97),roof=1.170,mir=-.040,floor=.215,inset=.034)
ORG={'Wheel_F':(0,*FC),'Wheel_R':(0,*RC),'SteeringWheel':ST}
