# Начинка купе: решётка, фары с тремя огнями, заборники, фонари из трёх секций, трубы, антикрыло, диски, салон.
from lib import *
import body
from body import B,low3,FC,RC,RIM,n,r,s
at=lambda o,d:B.hit(np.array([o],float),np.array([d],float))[0]
fy=lambda x,z:float(at((x,-1.35,z),(0,-1,0))[1]); ry=lambda x,z:float(at((x,1.45,z),(0,1,0))[1]); sx=lambda y,z:float(at((.3,y,z),(1,0,0))[0])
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
# ---- решётка, губа ----
rim=RIM['gril']; bowl(rim,(0,-1,0),.07,'Black',shrink=1.,mirror=False); mesh(rim,np.linspace(.300,.530,9),np.linspace(.03,.46,13),.022,.50); mesh(rim,(.630,.655,.680,.703),(),.022,.46)
B_=[]
for x in np.linspace(0,.505,9): y=float(onrim(rim[0])(x,.58)); B_.append([(x,y+.05,.606),(x,y+.004,.600),(x,y-.004,.585),(x,y+.004,.562),(x,y+.05,.556)])
add('Body','Black',*outward(*grid(B_),(.25,-2.2,.58)),45)
L_=[]
for x in np.linspace(0,.90,16):
    y=fy(min(x,.84),.200) if x<.86 else fy(.84,.2)+.06*(x-.84)/.06; L_.append([(x,y+.05,.196),(x,y-.030,.188),(x,y-.036,.180),(x,y-.028,.172),(x,y+.05,.168)])
add('Body','Black',*outward(*grid(L_),(.4,-1.9,.18)),40)
add('Body','Plate',*box((0,fy(0,.36)-.004,.340),(.26,.004,.052),.002),20,mirror=False)
# ---- фары ----
rim=RIM['bump'][1]; bowl(rim,(.5,-.86,.1),.055,'Black',shrink=.95); y=fy(.700,.716)+.036; drum((.700,y,.716),(.22,-1,.03),.036,.06,26)
for x in(.520,.565,.610): add('Body','Light',*tube([(x+a,fy(x+a,.690+b)+.010,.690+b) for a,b in((-.016,-.022),(0,0),(.022,.034))],.0065,8),60)
cover(rim,(.5,-.86,.1),'GlassLight',bulge=.005,off=.001)
# ---- боковые заборники: чаша, перекладина, поворотник ----
rim=RIM['bump'][2]; bowl(rim,(.45,-.89,0),.07,'Black',shrink=.97)
for z0,z1,m,o,a0,a1 in((.425,.452,'Paint',.002,10,72),(.478,.530,'GlassOrange',-.012,16,60)):
    wrap(at,(.45,-1.85),a0,a1,lambda u:z0+.012*u,lambda u:z1,m,off=o,g=-1,nx=12,inset=.03)
# ---- капотная решётка ----
rim=RIM['vent']; bowl(rim,(0,0,1),.030,'Black',shrink=1.,mirror=False); P=rim[0]; zt=lambda x,y:float(at((x,y,.5),(0,0,1))[2])
for y in np.linspace(-1.47,-1.12,6):
    w=float(np.interp(y,[-1.52,-1.08],[.190,.250])); X=np.linspace(0,w,7); add('Body','Black',*outward(*grid([[(x,y+dy,zt(x,y)+dz) for x in X] for dy,dz in((-.020,-.026),(-.024,-.012),(.022,.001),(.026,-.004),(.010,-.026))]),(w/2,y,.9)),40)
for x in(.085,.17): add('Body','Black',*tube([(x,y,zt(x,y)-.004) for y in np.linspace(-1.52,-1.08,7)],.004,6),60)
for x in(.44,): p=(x,-1.93,zt(x,-1.93)); lathe(p,(0,-.1,1),[(0,.030),(.006,.029),(.008,.020),(.004,.018),(.004,.0005)],18,mat='Black')
# ---- корма ----
rim=RIM['mid']; bowl(rim,(0,1,0),.012,'Black',shrink=1.,mirror=False); mesh(rim,(.80,.835,.87),(),.004,.415,sg=1)
rim=RIM['tail'][1]; bowl(rim,(.3,.95,0),.022,'Black',shrink=.97)
for a,b in((78.5,87.5),(65.5,76)): wrap(at,(.45,1.86),a,b,lambda u:.765,lambda u:.904,'Taillight',off=.004,nx=5)
wrap(at,(.45,1.86),30.5,63,lambda u:.776-.010*u,lambda u:.886+.018*u,'Taillight',off=.004)
rim=RIM['plate']; bowl(rim,(0,1,0),.020,'Black',shrink=1.,mirror=False); y=float(rim[0][:,1].min()); add('Body','Plate',*box((0,y-.010,.596),(.26,.004,.055),.002),20,mirror=False)
for x,z,R in(body.X1,body.X2): y=ry(x,z); lathe((x,y,z),(.03,1,0),[(-.30,R*.82),(.020,R*.94),(.028,R*.91),(.024,R*.82),(-.12,R*.80)],26,mat='Chrome'); lathe((x,y,z),(.03,1,0),[(-.12,R*.80),(-.12,.0005)],26,mat='Black')
rim=RIM['dc']; bowl(rim,(0,1,0),.09,'Black',shrink=1.,mirror=False)
for x in(.06,.17,.28): add('Body','Black',*box((x,ry(x,.30)-.050,.300),(.005,.050,.080),.002),20)
# ---- антикрыло ----
CH=[(0,0),(.012,.012),(.06,.020),(.14,.020),(.21,.026),(.262,.042),(.268,.038),(.250,.020),(.18,.000),(.10,-.007),(.04,-.008),(.012,-.006)]
def rib(x): return [(x,2.015-.10*x*x+c,1.150-.022*(x/.75)**2+h) for c,h in CH]
R=[rib(x) for x in np.linspace(0,.745,7)]; V,F=grid(R,True); add('Wing','Black',*outward(V,F,(.37,2.13,1.15)),45)
add('Wing','Black',*box((.750,2.105,1.120),(.004,.165,.050),.002),30)
for x in(.560,):
    z=zt(x,2.02); add('Wing','Black',*outward(*grid([[(x+.006*k,1.955,z-.004),(x+.010*k,2.05,zt(x,2.05)-.006),(x+.006*k,2.13,1.145),(x+.006*k,2.05,1.150)] for k in(-1,1)],True),(x,2.04,1.07)),30)
# ---- ручки, зеркала, дворники, жабра в крыле ----
rim=RIM['door'][1]; bowl(rim,(1,0,0),.018,'Black',shrink=.95); c=rim[0].mean(0); add('Body','Paint',*box((c[0]-.001,c[1],c[2]+.006),(.008,.096,.010),.005),35)
mirror((.930,-.345,1.055),.098,.060,(.785,-.400,.985),mat='Black')
for a,b in(((.08,-.890,1.010),(-.56,-.800,1.032)),((.60,-.815,.990),(.02,-.825,1.048))): add('Body','Black',*tube([a,(a[0]*.6+b[0]*.4,a[1]+.016,a[2]+.018),b],.0055,6),60,mirror=False)
# ---- колёса, ниши, днище ----
wheel('F',(0,*FC),.350,.655,.950,.885,.262,.938,math.radians(90),spokes=7,hw=.375,ri=.088,hub=.044,mat='Rim',bolts=0); wheel('R',(0,*RC),.350,.632,.945,.878,.262,.933,math.radians(90),spokes=7,hw=.375,ri=.088,hub=.044,mat='Rim',bolts=0)
for c,rad in((FC,body.RF_+.005),(RC,body.RR_+.005)): arch((0,*c),rad,.52,.915,(-.10,math.pi+.10))
for P in([(0,-2.26,.186),(.50,-2.16,.186),(.50,1.88,.186),(0,1.88,.186)],[(.50,-1.07,.186),(.880,-1.07,.186),(.890,.92,.186),(.50,.92,.186)],[(.50,-2.16,.186),(.72,-2.02,.190),(.86,-1.82,.194),(.50,-1.82,.186)],[(0,1.88,.186),(.50,1.88,.186),(.50,2.12,.222),(0,2.18,.222)],[(.50,1.675,.236),(.86,1.675,.236),(.76,2.02,.230),(.50,2.12,.222)]): plate('Body','Black',P,up=(0,0,-1))
# ---- салон ----
ST=cabin(at,dy=-.090,dz=.080,w=.725,front=-.85,back=.55,shelf=(1.04,1.56),belt=.965,wall=(None,1.05),roof=1.262,mir=-.225,floor=.220,inset=.034)
ORG={'Wheel_F':(0,*FC),'Wheel_R':(0,*RC),'SteeringWheel':ST}
